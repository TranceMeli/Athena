using System.Text;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Configuration;
using Athena.Api.Common.Contracts;
using Athena.Api.Common.Email;
using Athena.Api.Common.RateLimiting;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Identity;

public static class AuthEndpoints
{
    private const string UsernameTakenMessage = "This username is already taken.";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth")
            .WithTags("Auth")
            .RequireRateLimiting(RateLimitingExtensions.AuthPolicy);

        group.MapPost("/register", Register);
        group.MapPost("/confirm-email", ConfirmEmail);
        group.MapPost("/resend-confirmation", ResendConfirmation);

        app.MapSessionEndpoints();
        app.MapAccountEndpoints();
        app.MapPrivacyEndpoints();
        app.MapMfaEndpoints();
        app.MapAuditEndpoints();
        app.MapAdminEndpoints();

        return app;
    }

    /// <summary>
    /// Registrierung. Antwortet bei bereits bekannter E-Mail-Adresse genauso wie bei neuer (202),
    /// damit sich nicht ermitteln laesst, wer ein Konto hat. Der Benutzername ist oeffentlich und
    /// darf daher als "vergeben" gemeldet werden (409).
    /// </summary>
    private static async Task<IResult> Register(
        RegisterRequest request,
        UserManager<AppUser> users,
        IProfileProvisioning profiles,
        AthenaDbContext db,
        IEmailSender mail,
        IOptions<AthenaOptions> options,
        TimeProvider time,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("Athena.Auth");

        var errors = AuthValidation.ValidateRegistration(request);
        foreach (var (field, messages) in profiles.Validate(request.Username, request.DisplayName))
        {
            errors[field] = messages;
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var email = request.Email!.Trim();
        var displayName = request.DisplayName!.Trim();

        if (await users.FindByEmailAsync(email) is not null)
        {
            await TrySendAsync(mail, AuthEmails.AlreadyRegistered(email), logger, cancellationToken);
            return Results.Accepted();
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var now = time.GetUtcNow();
        var user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            Email = email,
            TermsAcceptedAt = now,
            CreatedAt = now,
        };

        var created = await users.CreateAsync(user, request.Password!);
        if (!created.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);

            if (created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                // Gleichzeitige Registrierung derselben Adresse: wie "bereits vorhanden" behandeln.
                await TrySendAsync(mail, AuthEmails.AlreadyRegistered(email), logger, cancellationToken);
                return Results.Accepted();
            }

            return Results.ValidationProblem(IdentityErrorMapper.ToErrors(created.Errors));
        }

        var roleResult = await users.AddToRoleAsync(user, Roles.User);
        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);
            logger.LogError("Could not assign role {Role}: {Errors}", Roles.User, roleResult.Errors);
            return ProblemCodes.Problem("Registration failed.", StatusCodes.Status500InternalServerError, ProblemCodes.RegistrationFailed);
        }

        var outcome = await profiles.CreateAsync(user.Id, request.Username!, displayName, cancellationToken);
        if (outcome == ProvisionOutcome.UsernameTaken)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Results.ValidationProblem(
                new Dictionary<string, string[]> { ["username"] = [UsernameTakenMessage] },
                statusCode: StatusCodes.Status409Conflict);
        }

        await transaction.CommitAsync(cancellationToken);

        await SendConfirmationAsync(user, displayName, users, mail, options.Value, logger, cancellationToken);
        return Results.Accepted();
    }

    private static async Task<IResult> ConfirmEmail(ConfirmEmailRequest request, UserManager<AppUser> users)
    {
        if (request.UserId is null || string.IsNullOrWhiteSpace(request.Token))
        {
            return InvalidLink();
        }

        var user = await users.FindByIdAsync(request.UserId.Value.ToString());
        if (user is null)
        {
            return InvalidLink();
        }

        if (user.EmailConfirmed)
        {
            return Results.NoContent();
        }

        string token;
        try
        {
            token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(request.Token));
        }
        catch (FormatException)
        {
            return InvalidLink();
        }

        var result = await users.ConfirmEmailAsync(user, token);
        return result.Succeeded ? Results.NoContent() : InvalidLink();
    }

    /// <summary>Sendet den Bestaetigungslink erneut. Antwortet immer mit 202 (keine Kontoabfrage).</summary>
    private static async Task<IResult> ResendConfirmation(
        ResendConfirmationRequest request,
        UserManager<AppUser> users,
        IEmailSender mail,
        IOptions<AthenaOptions> options,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var email = request.Email?.Trim();
        if (!AuthValidation.IsValidEmail(email))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["email"] = ["Enter a valid email address."],
            });
        }

        var user = await users.FindByEmailAsync(email!);
        if (user is { EmailConfirmed: false })
        {
            await SendConfirmationAsync(
                user, displayName: null, users, mail, options.Value,
                loggerFactory.CreateLogger("Athena.Auth"), cancellationToken);
        }

        return Results.Accepted();
    }

    private static async Task SendConfirmationAsync(
        AppUser user,
        string? displayName,
        UserManager<AppUser> users,
        IEmailSender mail,
        AthenaOptions options,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = $"{options.PublicOrigin.TrimEnd('/')}/confirm-email?userId={user.Id}&token={encoded}";

        await TrySendAsync(mail, AuthEmails.ConfirmEmail(user.Email!, displayName, link), logger, cancellationToken);
    }

    /// <summary>Ein Fehler beim Mailversand darf die Registrierung nicht scheitern lassen (erneut senden ist moeglich).</summary>
    internal static async Task TrySendAsync(
        IEmailSender mail, EmailMessage message, ILogger logger, CancellationToken cancellationToken)
    {
        try
        {
            await mail.SendAsync(message, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not send email to {To}", message.To);
        }
    }

    internal static IResult InvalidLink() =>
        ProblemCodes.Problem(
            "The link is invalid or has expired.",
            StatusCodes.Status400BadRequest,
            ProblemCodes.InvalidLink);
}
