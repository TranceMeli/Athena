using System.Net.Mail;
using System.Security.Claims;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;
using Athena.Api.Common.Email;
using Athena.Api.Common.RateLimiting;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Conversations;

public sealed record InquiryRequest(string? Kind, string? Name, string? Email, string? Message, string? WorkSlug, string? Website);

public sealed record InquiryDto(
    Guid Id,
    string Kind,
    string SenderName,
    string SenderEmail,
    string Message,
    bool IsNew,
    DateTimeOffset CreatedAt,
    string? WorkTitle,
    string? WorkSlug);

public sealed record InquiryListResponse(int Unread, IReadOnlyList<InquiryDto> Items);

public static class InquiryEndpoints
{
    private const int MaxListed = 100;

    public static IEndpointRouteBuilder MapInquiryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/profiles/{username}/inquiries", Send)
            .WithTags("Inquiries")
            .RequireRateLimiting(RateLimitingExtensions.InquiryPolicy);

        var own = app.MapGroup("/api/me/inquiries").WithTags("Inquiries").RequireAuthorization();
        own.MapGet("", List);
        own.MapPost("/{id:guid}/read", MarkRead);
        own.MapDelete("/{id:guid}", Remove);
        return app;
    }

    internal static Dictionary<string, string[]> Validate(InquiryRequest r, out InquiryKind kind)
    {
        var errors = new Dictionary<string, string[]>();
        if (!Enum.TryParse(r.Kind, true, out kind) || !Enum.IsDefined(kind))
        {
            errors["kind"] = ["Choose what your message is about."];
        }

        var name = (r.Name ?? "").Trim();
        if (name.Length is 0 or > 100 || name.Any(char.IsControl))
        {
            errors["name"] = ["Enter your name (up to 100 characters)."];
        }

        if (!IsEmail(r.Email))
        {
            errors["email"] = ["Enter a valid email address."];
        }

        var message = (r.Message ?? "").Trim();
        if (message.Length is < 10 or > 3000)
        {
            errors["message"] = ["Write between 10 and 3000 characters."];
        }

        return errors;
    }

    private static bool IsEmail(string? value)
    {
        var text = (value ?? "").Trim();
        return text.Length is > 0 and <= 254
            && !text.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))
            && MailAddress.TryCreate(text, out var address)
            && address.Address == text;
    }

    private static async Task<IResult> Send(
        string username, InquiryRequest request, AthenaDbContext db, IProfileLookup profiles, IAccountStatus accounts,
        IPortfolio portfolio, IEmailSender mail, TimeProvider time, ILogger<InquiryRequest> log, CancellationToken ct)
    {
        var errors = Validate(request, out var kind);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (!string.IsNullOrWhiteSpace(request.Website))
        {
            return Results.NoContent(); // Honeypot: ein Mensch fuellt das versteckte Feld nicht aus; Bots merken nichts
        }

        var profile = await profiles.FindRefByUsernameAsync(username, ct);
        var email = profile is null ? null : await accounts.GetEmailAsync(profile.UserId, ct);
        if (profile is null || email is null)
        {
            return Results.NotFound();
        }

        PortfolioWork? work = null;
        if (!string.IsNullOrWhiteSpace(request.WorkSlug))
        {
            work = await portfolio.FindWorkAsync(profile.ProfileId, request.WorkSlug, ct);
            if (work is not { IsPublic: true })
            {
                work = null;
            }
        }

        var inquiry = new Inquiry
        {
            Id = Guid.CreateVersion7(),
            ProfileId = profile.ProfileId,
            WorkId = work?.Id,
            Kind = kind,
            SenderName = request.Name!.Trim(),
            SenderEmail = request.Email!.Trim(),
            Message = request.Message!.Trim(),
            CreatedAt = time.GetUtcNow(),
        };
        db.Inquiries.Add(inquiry);
        await db.SaveChangesAsync(ct);

        try
        {
            var about = work is null ? "your profile" : $"\"{work.Title}\"";
            await mail.SendAsync(new EmailMessage(
                email,
                $"New inquiry on ATHENA: {kind}",
                $"{inquiry.SenderName} <{inquiry.SenderEmail}> sent you a message about {about}.\n\n{inquiry.Message}\n\n" +
                "You can answer by replying to this address. The message is also in your studio inbox."), ct);
        }
        catch (Exception ex)
        {
            // Die Anfrage ist gespeichert und im Posteingang; ein Mailfehler darf sie nicht verlieren.
            log.LogWarning(ex, "Inquiry {InquiryId} saved, but the notification mail failed.", inquiry.Id);
        }

        return Results.NoContent();
    }

    private static async Task<IResult> List(ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, IPortfolio portfolio, CancellationToken ct)
    {
        var mine = await profiles.FindRefByUserIdAsync(user.GetUserId()!.Value, ct);
        if (mine is null)
        {
            return Results.Ok(new InquiryListResponse(0, []));
        }

        var unread = await db.Inquiries.CountAsync(i => i.ProfileId == mine.ProfileId && i.ReadAt == null, ct);
        var rows = await db.Inquiries.AsNoTracking()
            .Where(i => i.ProfileId == mine.ProfileId)
            .OrderByDescending(i => i.CreatedAt)
            .Take(MaxListed)
            .ToListAsync(ct);

        var works = new Dictionary<Guid, PortfolioWork?>();
        foreach (var id in rows.Where(i => i.WorkId is not null).Select(i => i.WorkId!.Value).Distinct())
        {
            works[id] = await portfolio.FindWorkAsync(id, ct);
        }

        return Results.Ok(new InquiryListResponse(unread, rows.Select(i =>
        {
            PortfolioWork? work = null;
            if (i.WorkId is { } w)
            {
                works.TryGetValue(w, out work);
            }

            return new InquiryDto(i.Id, i.Kind.ToString(), i.SenderName, i.SenderEmail, i.Message, i.ReadAt is null, i.CreatedAt, work?.Title, work?.Slug);
        }).ToList()));
    }

    private static async Task<IResult> MarkRead(Guid id, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, TimeProvider time, CancellationToken ct)
    {
        var inquiry = await FindOwnAsync(id, user, db, profiles, ct);
        if (inquiry is null)
        {
            return Results.NotFound();
        }

        inquiry.ReadAt ??= time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Remove(Guid id, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, CancellationToken ct)
    {
        var inquiry = await FindOwnAsync(id, user, db, profiles, ct);
        if (inquiry is null)
        {
            return Results.NotFound();
        }

        db.Inquiries.Remove(inquiry);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<Inquiry?> FindOwnAsync(Guid id, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, CancellationToken ct)
    {
        var mine = await profiles.FindRefByUserIdAsync(user.GetUserId()!.Value, ct);
        return mine is null ? null : await db.Inquiries.FirstOrDefaultAsync(i => i.Id == id && i.ProfileId == mine.ProfileId, ct);
    }
}

public static class ConversationsFeature
{
    public static IServiceCollection AddConversationsFeature(this IServiceCollection services) =>
        services.AddScoped<IUserDataSource, ConversationsDataSource>();

    public static IEndpointRouteBuilder MapConversationsEndpoints(this IEndpointRouteBuilder app) =>
        app.MapCommentEndpoints().MapInquiryEndpoints();
}
