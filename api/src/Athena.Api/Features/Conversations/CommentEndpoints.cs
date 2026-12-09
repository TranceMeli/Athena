using System.Security.Claims;
using Athena.Api.Common.Authorization;
using Athena.Api.Common.Contracts;
using Athena.Api.Common.RateLimiting;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Conversations;

public sealed record CommentRequest(string? Body, Guid? ParentId);

public sealed record HiddenRequest(bool Hidden);

public sealed record ReportRequest(string? Reason);

public sealed record ResolveReportRequest(string? Action);

public sealed record CommentDto(
    Guid Id,
    string? AuthorUsername,
    string? AuthorName,
    string? Body,
    bool Deleted,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt,
    bool Mine,
    IReadOnlyList<CommentDto> Replies);

public sealed record CommentListResponse(bool Enabled, IReadOnlyList<CommentDto> Items);

public sealed record InboxComment(
    Guid Id,
    Guid? ParentId,
    string AuthorUsername,
    string AuthorName,
    string Body,
    string Status,
    bool IsNew,
    DateTimeOffset CreatedAt,
    string? WorkTitle,
    string? WorkSlug);

public sealed record InboxResponse(int Unseen, IReadOnlyList<InboxComment> Items);

public sealed record AdminReport(
    Guid CommentId,
    string Body,
    string Status,
    string AuthorUsername,
    string? OwnerUsername,
    int Reports,
    IReadOnlyList<string> Reasons,
    DateTimeOffset FirstReportedAt);

public static class CommentEndpoints
{
    private const int MaxRoots = 200;
    private const int MaxInbox = 100;
    private const int MaxBodyLength = 2000;
    private const int MaxReasonLength = 500;

    public static IEndpointRouteBuilder MapCommentEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/profiles/{username}/comments", (string username, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, IAccountStatus accounts, IPortfolio portfolio, CancellationToken ct) =>
            List(username, null, user, db, profiles, accounts, portfolio, ct)).WithTags("Comments");
        app.MapGet("/api/profiles/{username}/works/{slug}/comments", (string username, string slug, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, IAccountStatus accounts, IPortfolio portfolio, CancellationToken ct) =>
            List(username, slug, user, db, profiles, accounts, portfolio, ct)).WithTags("Comments");

        app.MapPost("/api/profiles/{username}/comments", (string username, CommentRequest request, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, IAccountStatus accounts, IPortfolio portfolio, TimeProvider time, CancellationToken ct) =>
            Post(username, null, request, user, db, profiles, accounts, portfolio, time, ct))
            .WithTags("Comments").RequireAuthorization().RequireRateLimiting(RateLimitingExtensions.CommentPolicy);
        app.MapPost("/api/profiles/{username}/works/{slug}/comments", (string username, string slug, CommentRequest request, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, IAccountStatus accounts, IPortfolio portfolio, TimeProvider time, CancellationToken ct) =>
            Post(username, slug, request, user, db, profiles, accounts, portfolio, time, ct))
            .WithTags("Comments").RequireAuthorization().RequireRateLimiting(RateLimitingExtensions.CommentPolicy);

        var own = app.MapGroup("/api/me/comments").WithTags("Comments").RequireAuthorization();
        own.MapPut("/{id:guid}", Edit);
        own.MapDelete("/{id:guid}", Delete);
        own.MapPut("/{id:guid}/hidden", SetHidden);
        own.MapPost("/{id:guid}/report", Report).RequireRateLimiting(RateLimitingExtensions.CommentPolicy);
        own.MapGet("/inbox", Inbox);
        own.MapPost("/inbox/seen", MarkSeen);

        var admin = app.MapGroup("/api/admin/reports").WithTags("Admin").RequireAuthorization(AuthPolicies.Admin);
        admin.MapGet("", ListReports);
        admin.MapPost("/{commentId:guid}/resolve", ResolveReport);
        return app;
    }

    internal static string? CleanBody(string? body)
    {
        var text = (body ?? "").Replace("\r\n", "\n").Trim();
        if (text.Length is 0 or > MaxBodyLength || text.Any(c => char.IsControl(c) && c != '\n'))
        {
            return null;
        }

        return text;
    }

    private static IResult BodyProblem() =>
        Results.ValidationProblem(new Dictionary<string, string[]> { ["body"] = [$"Write between 1 and {MaxBodyLength} characters."] });

    // ---------- Lesen ----------

    private static async Task<IResult> List(
        string username, string? slug, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles,
        IAccountStatus accounts, IPortfolio portfolio, CancellationToken ct)
    {
        var target = await ResolveAsync(username, slug, profiles, accounts, portfolio, ct);
        if (target is null)
        {
            return Results.NotFound();
        }

        if (!await profiles.AreCommentsEnabledAsync(target.Profile.ProfileId, ct))
        {
            return Results.Ok(new CommentListResponse(false, []));
        }

        var workId = target.Work?.Id;
        var all = await db.Comments.AsNoTracking()
            .Where(c => c.ProfileId == target.Profile.ProfileId && c.WorkId == workId && c.Status != CommentStatus.Hidden)
            .OrderBy(c => c.CreatedAt)
            .Take(MaxRoots * 5)
            .ToListAsync(ct);

        var authors = await profiles.FindRefsByUserIdsAsync(all.Where(c => c.AuthorUserId != null).Select(c => c.AuthorUserId!.Value).Distinct().ToList(), ct);
        var me = user.GetUserId();
        var replies = all.Where(c => c.ParentId is not null && c.Status == CommentStatus.Visible).ToLookup(c => c.ParentId!.Value);

        CommentDto Map(Comment c, IReadOnlyList<CommentDto> children)
        {
            var deleted = c.Status == CommentStatus.Deleted;
            ProfileRef? a = null;
            if (c.AuthorUserId is { } authorId)
            {
                authors.TryGetValue(authorId, out a);
            }

            return new CommentDto(
                c.Id,
                deleted ? null : a?.Username,
                deleted ? null : a?.DisplayName,
                deleted ? null : c.Body,
                deleted,
                c.CreatedAt,
                c.EditedAt,
                me is not null && me == c.AuthorUserId,
                children);
        }

        var items = all
            .Where(c => c.ParentId is null)
            .Select(c => (Comment: c, Children: replies[c.Id].Select(r => Map(r, [])).ToList()))
            .Where(x => x.Comment.Status == CommentStatus.Visible || x.Children.Count > 0) // geloeschte nur mit Antworten
            .Take(MaxRoots)
            .Select(x => Map(x.Comment, x.Children))
            .ToList();
        return Results.Ok(new CommentListResponse(true, items));
    }

    // ---------- Schreiben ----------

    private static async Task<IResult> Post(
        string username, string? slug, CommentRequest request, ClaimsPrincipal user, AthenaDbContext db,
        IProfileLookup profiles, IAccountStatus accounts, IPortfolio portfolio, TimeProvider time, CancellationToken ct)
    {
        var userId = user.GetUserId()!.Value;
        var target = await ResolveAsync(username, slug, profiles, accounts, portfolio, ct);
        if (target is null)
        {
            return Results.NotFound();
        }

        if (!await profiles.AreCommentsEnabledAsync(target.Profile.ProfileId, ct))
        {
            return ProblemCodes.Problem("Comments are turned off here.", StatusCodes.Status403Forbidden, ProblemCodes.CommentsDisabled);
        }

        var body = CleanBody(request.Body);
        if (body is null)
        {
            return BodyProblem();
        }

        if (request.ParentId is { } parentId)
        {
            var parent = await db.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.Id == parentId, ct);
            if (parent is null || parent.ParentId is not null || parent.Status != CommentStatus.Visible
                || parent.ProfileId != target.Profile.ProfileId || parent.WorkId != target.Work?.Id)
            {
                return ProblemCodes.Problem("You can only reply to a visible comment.", StatusCodes.Status422UnprocessableEntity, ProblemCodes.InvalidParent);
            }
        }

        var now = time.GetUtcNow();
        var comment = new Comment
        {
            Id = Guid.CreateVersion7(),
            AuthorUserId = userId,
            ProfileId = target.Profile.ProfileId,
            WorkId = target.Work?.Id,
            ParentId = request.ParentId,
            Body = body,
            Status = CommentStatus.Visible,
            CreatedAt = now,
            SeenByOwnerAt = target.Profile.UserId == userId ? now : null, // eigene Kommentare sind nie "neu"
        };
        db.Comments.Add(comment);
        await db.SaveChangesAsync(ct);

        var me = await profiles.FindRefByUserIdAsync(userId, ct);
        return Results.Created($"/api/me/comments/{comment.Id}", new CommentDto(
            comment.Id, me?.Username, me?.DisplayName, comment.Body, false, comment.CreatedAt, null, true, []));
    }

    private static async Task<IResult> Edit(Guid id, CommentRequest request, ClaimsPrincipal user, AthenaDbContext db, TimeProvider time, CancellationToken ct)
    {
        var userId = user.GetUserId()!.Value;
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == id && c.AuthorUserId == userId, ct);
        if (comment is null || comment.Status != CommentStatus.Visible)
        {
            return Results.NotFound();
        }

        var body = CleanBody(request.Body);
        if (body is null)
        {
            return BodyProblem();
        }

        if (body != comment.Body)
        {
            comment.Body = body;
            comment.EditedAt = time.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }

        return Results.NoContent();
    }

    /// <summary>Loeschen darf der Autor und der Besitzer des Profils. Der Text wird entfernt, nicht nur versteckt.</summary>
    private static async Task<IResult> Delete(Guid id, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, CancellationToken ct)
    {
        var userId = user.GetUserId()!.Value;
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (comment is null)
        {
            return Results.NotFound();
        }

        if (comment.AuthorUserId != userId && !await OwnsProfileAsync(comment.ProfileId, userId, profiles, ct))
        {
            return Results.NotFound();
        }

        MakeDeleted(comment);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> SetHidden(Guid id, HiddenRequest request, ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, CancellationToken ct)
    {
        var userId = user.GetUserId()!.Value;
        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (comment is null || comment.Status == CommentStatus.Deleted || !await OwnsProfileAsync(comment.ProfileId, userId, profiles, ct))
        {
            return Results.NotFound();
        }

        comment.Status = request.Hidden ? CommentStatus.Hidden : CommentStatus.Visible;
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Report(Guid id, ReportRequest request, ClaimsPrincipal user, AthenaDbContext db, TimeProvider time, CancellationToken ct)
    {
        var userId = user.GetUserId()!.Value;
        var reason = (request.Reason ?? "").Trim();
        if (reason.Length is 0 or > MaxReasonLength)
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["reason"] = [$"Write between 1 and {MaxReasonLength} characters."] });
        }

        var comment = await db.Comments.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        if (comment is null || comment.Status != CommentStatus.Visible || comment.AuthorUserId == userId)
        {
            return Results.NotFound();
        }

        if (!await db.CommentReports.AnyAsync(r => r.CommentId == id && r.ReporterUserId == userId, ct))
        {
            db.CommentReports.Add(new CommentReport
            {
                Id = Guid.CreateVersion7(),
                CommentId = id,
                ReporterUserId = userId,
                Reason = reason,
                CreatedAt = time.GetUtcNow(),
            });
            await db.SaveChangesAsync(ct);
        }

        return Results.NoContent();
    }

    // ---------- Posteingang des Kuenstlers ----------

    private static async Task<IResult> Inbox(ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, IPortfolio portfolio, CancellationToken ct)
    {
        var userId = user.GetUserId()!.Value;
        var mine = await profiles.FindRefByUserIdAsync(userId, ct);
        if (mine is null)
        {
            return Results.Ok(new InboxResponse(0, []));
        }

        var unseen = await db.Comments.CountAsync(c => c.ProfileId == mine.ProfileId && c.SeenByOwnerAt == null && c.Status != CommentStatus.Deleted, ct);
        var rows = await db.Comments.AsNoTracking()
            .Where(c => c.ProfileId == mine.ProfileId && c.Status != CommentStatus.Deleted)
            .OrderByDescending(c => c.CreatedAt)
            .Take(MaxInbox)
            .ToListAsync(ct);
        var authors = await profiles.FindRefsByUserIdsAsync(rows.Where(c => c.AuthorUserId != null).Select(c => c.AuthorUserId!.Value).Distinct().ToList(), ct);

        var works = new Dictionary<Guid, PortfolioWork?>();
        foreach (var workId in rows.Where(c => c.WorkId is not null).Select(c => c.WorkId!.Value).Distinct())
        {
            works[workId] = await portfolio.FindWorkAsync(workId, ct);
        }

        var items = rows.Select(c =>
        {
            ProfileRef? a = null;
            if (c.AuthorUserId is { } authorId)
            {
                authors.TryGetValue(authorId, out a);
            }

            PortfolioWork? work = null;
            if (c.WorkId is { } w)
            {
                works.TryGetValue(w, out work);
            }

            return new InboxComment(c.Id, c.ParentId, a?.Username ?? "", a?.DisplayName ?? "", c.Body, c.Status.ToString(),
                c.SeenByOwnerAt is null, c.CreatedAt, work?.Title, work?.Slug);
        }).ToList();
        return Results.Ok(new InboxResponse(unseen, items));
    }

    private static async Task<IResult> MarkSeen(ClaimsPrincipal user, AthenaDbContext db, IProfileLookup profiles, TimeProvider time, CancellationToken ct)
    {
        var mine = await profiles.FindRefByUserIdAsync(user.GetUserId()!.Value, ct);
        if (mine is not null)
        {
            var now = time.GetUtcNow();
            await db.Comments
                .Where(c => c.ProfileId == mine.ProfileId && c.SeenByOwnerAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.SeenByOwnerAt, now), ct);
        }

        return Results.NoContent();
    }

    // ---------- Admin ----------

    private static async Task<IResult> ListReports(AthenaDbContext db, IProfileLookup profiles, CancellationToken ct)
    {
        var open = await db.CommentReports.AsNoTracking().Where(r => r.ResolvedAt == null).ToListAsync(ct);
        var ids = open.Select(r => r.CommentId).Distinct().ToList();
        var comments = await db.Comments.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
        var authors = await profiles.FindRefsByUserIdsAsync(comments.Values.Where(c => c.AuthorUserId != null).Select(c => c.AuthorUserId!.Value).Distinct().ToList(), ct);
        var owners = await profiles.FindRefsByProfileIdsAsync(comments.Values.Select(c => c.ProfileId).Distinct().ToList(), ct);

        var result = open.GroupBy(r => r.CommentId)
            .Where(g => comments.ContainsKey(g.Key))
            .Select(g =>
            {
                var c = comments[g.Key];
                ProfileRef? a = null;
            if (c.AuthorUserId is { } authorId)
            {
                authors.TryGetValue(authorId, out a);
            }

                owners.TryGetValue(c.ProfileId, out var o);
                return new AdminReport(c.Id, c.Body, c.Status.ToString(), a?.Username ?? "", o?.Username, g.Count(),
                    g.Select(r => r.Reason).Take(5).ToList(), g.Min(r => r.CreatedAt));
            })
            .OrderBy(r => r.FirstReportedAt)
            .ToList();
        return Results.Ok(result);
    }

    private static async Task<IResult> ResolveReport(Guid commentId, ResolveReportRequest request, ClaimsPrincipal admin, AthenaDbContext db, IAuditLog audit, TimeProvider time, CancellationToken ct)
    {
        var action = request.Action?.ToLowerInvariant();
        if (action is not ("hide" or "delete" or "dismiss"))
        {
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["action"] = ["Use hide, delete or dismiss."] });
        }

        var comment = await db.Comments.FirstOrDefaultAsync(c => c.Id == commentId, ct);
        if (comment is null)
        {
            return Results.NotFound();
        }

        if (action == "hide" && comment.Status == CommentStatus.Visible)
        {
            comment.Status = CommentStatus.Hidden;
        }
        else if (action == "delete")
        {
            MakeDeleted(comment);
        }

        var now = time.GetUtcNow();
        await db.CommentReports.Where(r => r.CommentId == commentId && r.ResolvedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ResolvedAt, now), ct);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(admin.GetUserId(), "report_resolved", $"{action}:{commentId}", ct);
        return Results.NoContent();
    }

    // ---------- Hilfen ----------

    private static void MakeDeleted(Comment comment)
    {
        comment.Status = CommentStatus.Deleted;
        comment.Body = "";
    }

    private static async Task<bool> OwnsProfileAsync(Guid profileId, Guid userId, IProfileLookup profiles, CancellationToken ct) =>
        (await profiles.FindRefByProfileIdAsync(profileId, ct))?.UserId == userId;

    private sealed record Target(ProfileRef Profile, PortfolioWork? Work);

    /// <summary>Ziel eines Kommentars: das Profil eines aktiven Kontos oder ein oeffentliches Werk darin. Sonst null (404).</summary>
    private static async Task<Target?> ResolveAsync(
        string username, string? slug, IProfileLookup profiles, IAccountStatus accounts, IPortfolio portfolio, CancellationToken ct)
    {
        var profile = await profiles.FindRefByUsernameAsync(username, ct);
        if (profile is null || !await accounts.IsActiveAsync(profile.UserId, ct))
        {
            return null;
        }

        if (slug is null)
        {
            return new Target(profile, null);
        }

        var work = await portfolio.FindWorkAsync(profile.ProfileId, slug, ct);
        return work is { IsPublic: true } ? new Target(profile, work) : null;
    }
}
