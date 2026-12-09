using System.Security.Claims;
using System.Text.Json;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;
using Athena.Api.Common.Email;
using Athena.Api.Common.RateLimiting;
using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

public sealed record DeleteAccountRequest(string? Password);

/// <summary>Auskunft, Datenuebertragbarkeit und Loeschung des eigenen Kontos (Art. 15, 17 und 20 DSGVO).</summary>
public static class PrivacyEndpoints
{
    private static readonly JsonSerializerOptions ExportOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static IEndpointRouteBuilder MapPrivacyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/me")
            .WithTags("Privacy")
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitingExtensions.AuthPolicy);

        group.MapGet("/export", Export);
        group.MapGet("/export/media", ExportMedia);
        group.MapDelete("/account", DeleteAccount);
        return app;
    }

    /// <summary>Alle eigenen Daten als eine JSON-Datei. Die Abschnitte liefern die Module (IUserDataSource).</summary>
    private static async Task<IResult> Export(
        ClaimsPrincipal principal,
        UserManager<AppUser> users,
        SessionService sessions,
        IEnumerable<IUserDataSource> sources,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        var userId = principal.GetUserId()!.Value;
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        var list = await sessions.ListAsync(userId, principal.GetSessionId(), cancellationToken);
        var document = new Dictionary<string, object?>
        {
            ["exportedAt"] = time.GetUtcNow(),
            ["note"] = "Your data from ATHENA. File addresses are relative to the site address. Password hashes and security tokens are never exported.",
            ["account"] = new
            {
                user.Email,
                user.EmailConfirmed,
                user.CreatedAt,
                user.TermsAcceptedAt,
                Sessions = list.Select(s => new { s.StartedAt, s.LastSeenAt, s.UserAgent }).ToList(),
            },
        };

        foreach (var source in sources.OrderBy(s => s.Section, StringComparer.Ordinal))
        {
            document[source.Section] = await source.ExportAsync(userId, cancellationToken);
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(document, ExportOptions);
        return Results.File(bytes, "application/json", "athena-export.json");
    }

    /// <summary>Alle eigenen Mediendateien als ZIP. Wird beim Erzeugen direkt an den Browser geschrieben (nicht im Speicher gesammelt).</summary>
    private static async Task<IResult> ExportMedia(
        ClaimsPrincipal principal, IProfileLookup profiles, IMediaArchive archive, CancellationToken cancellationToken)
    {
        var profile = await profiles.FindRefByUserIdAsync(principal.GetUserId()!.Value, cancellationToken);
        if (profile is null)
        {
            return Results.NotFound();
        }

        // ZipArchive schreibt synchron: erst in eine Temp-Datei (die beim Schliessen verschwindet), dann asynchron an den Browser.
        var temp = new FileStream(Path.Combine(Path.GetTempPath(), "athena-export-" + Guid.NewGuid().ToString("N")), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        try
        {
            await archive.WriteZipAsync(profile.ProfileId, temp, cancellationToken);
            temp.Position = 0;
        }
        catch
        {
            await temp.DisposeAsync();
            throw;
        }

        return Results.Stream(temp, "application/zip", "athena-files.zip");
    }

    /// <summary>
    /// Konto endgueltig loeschen. Verlangt das Passwort. Zuerst gehen die Mediendateien, dann das Konto
    /// (Profil, Werke, Sammlungen, Favoriten, Sitzungen verschwinden per Kaskade). Kommentare auf fremden Seiten bleiben anonymisiert.
    /// </summary>
    private static async Task<IResult> DeleteAccount(
        [Microsoft.AspNetCore.Mvc.FromBody] DeleteAccountRequest? request,
        HttpContext http,
        ClaimsPrincipal principal,
        UserManager<AppUser> users,
        IProfileLookup profiles,
        IMediaCleanup media,
        IAuditLog audit,
        AuthCookies cookies,
        IEmailSender mail,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request?.Password))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["password"] = ["Enter your password to confirm."] });
        }

        var userId = principal.GetUserId()!.Value;
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (!await AccountEndpoints.VerifyCurrentPasswordAsync(users, user, request!.Password!))
        {
            return AccountEndpoints.WrongCurrentPassword();
        }

        var email = user.Email!;
        var profile = await profiles.FindRefByUserIdAsync(userId, cancellationToken);
        if (profile is not null)
        {
            await media.DeleteAllForProfileAsync(profile.ProfileId, cancellationToken);
        }

        var result = await users.DeleteAsync(user);
        if (!result.Succeeded)
        {
            return Results.Problem(title: "The account could not be deleted.", statusCode: StatusCodes.Status500InternalServerError);
        }

        await audit.RecordAsync(userId, "account_deleted", null, cancellationToken);
        cookies.Clear(http.Response);
        await AuthEndpoints.TrySendAsync(mail, AuthEmails.AccountDeleted(email), loggerFactory.CreateLogger("Athena.Auth"), cancellationToken);
        return Results.NoContent();
    }
}
