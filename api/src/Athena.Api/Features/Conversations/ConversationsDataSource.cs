using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Features.Conversations;

/// <summary>Datenexport: selbst geschriebene Kommentare und die Anfragen, die der Kuenstler erhalten hat.</summary>
public sealed class ConversationsDataSource(AthenaDbContext db, IProfileLookup profiles) : IUserDataSource
{
    public string Section => "conversations";

    public async Task<object?> ExportAsync(Guid userId, CancellationToken cancellationToken)
    {
        var written = await db.Comments.AsNoTracking().Where(c => c.AuthorUserId == userId).OrderBy(c => c.CreatedAt).ToListAsync(cancellationToken);
        var owners = await profiles.FindRefsByProfileIdsAsync(written.Select(c => c.ProfileId).Distinct().ToList(), cancellationToken);

        var mine = await profiles.FindRefByUserIdAsync(userId, cancellationToken);
        var inquiries = mine is null
            ? []
            : await db.Inquiries.AsNoTracking().Where(i => i.ProfileId == mine.ProfileId).OrderBy(i => i.CreatedAt)
                .Select(i => new { Kind = i.Kind.ToString(), i.SenderName, i.SenderEmail, i.Message, i.CreatedAt, i.ReadAt }).ToListAsync(cancellationToken);

        return new
        {
            CommentsWritten = written.Select(c => new
            {
                OnProfile = owners.TryGetValue(c.ProfileId, out var o) ? o.Username : null,
                IsOnWork = c.WorkId != null,
                c.Body,
                Status = c.Status.ToString(),
                c.CreatedAt,
                c.EditedAt,
            }).ToList(),
            InquiriesReceived = inquiries,
        };
    }
}
