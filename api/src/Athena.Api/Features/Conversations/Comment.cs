using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Conversations;

public enum CommentStatus
{
    Visible,

    /// <summary>Hidden by the artist or admin; only the artist still sees the comment.</summary>
    Hidden,

    /// <summary>Deleted: the text is empty. The entry stays only as long as it has visible replies.</summary>
    Deleted,
}

/// <summary>
/// A comment on a profile (WorkId empty) or on a work. ProfileId is always the profile that owns the target;
/// that way the artist finds all comments with one query. Replies exist only one level deep (ParentId points to a top-level comment).
/// No IP address is stored.
/// </summary>
public sealed class Comment
{
    public Guid Id { get; set; }

    /// <summary>Author. Empty if the account was deleted: the comment stays anonymized ("Deleted user").</summary>
    public Guid? AuthorUserId { get; set; }

    public Guid ProfileId { get; set; }

    public Guid? WorkId { get; set; }

    public Guid? ParentId { get; set; }

    public string Body { get; set; } = "";

    public CommentStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? EditedAt { get; set; }

    /// <summary>When the artist saw the comment in the inbox (empty = new).</summary>
    public DateTimeOffset? SeenByOwnerAt { get; set; }
}

/// <summary>Report of a comment by a user. At most one per user and comment.</summary>
public sealed class CommentReport
{
    public Guid Id { get; set; }

    public Guid CommentId { get; set; }

    public Guid ReporterUserId { get; set; }

    public string Reason { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }
}

public enum InquiryKind
{
    Purchase,
    Commission,
    Collaboration,
    Other,
}

/// <summary>Inquiry of a visitor to an artist. The sender address goes only to the artist.</summary>
public sealed class Inquiry
{
    public Guid Id { get; set; }

    public Guid ProfileId { get; set; }

    public Guid? WorkId { get; set; }

    public InquiryKind Kind { get; set; }

    public string SenderName { get; set; } = "";

    public string SenderEmail { get; set; } = "";

    public string Message { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ReadAt { get; set; }
}

public sealed class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("comments");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Body).HasMaxLength(2000).IsRequired();
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.HasIndex(c => new { c.ProfileId, c.WorkId, c.CreatedAt });
        builder.HasIndex(c => c.ParentId);
        builder.HasOne<Comment>().WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CommentReportConfiguration : IEntityTypeConfiguration<CommentReport>
{
    public void Configure(EntityTypeBuilder<CommentReport> builder)
    {
        builder.ToTable("comment_reports");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Reason).HasMaxLength(500).IsRequired();
        builder.HasIndex(r => new { r.CommentId, r.ReporterUserId }).IsUnique();
        builder.HasOne<Comment>().WithMany().HasForeignKey(r => r.CommentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class InquiryConfiguration : IEntityTypeConfiguration<Inquiry>
{
    public void Configure(EntityTypeBuilder<Inquiry> builder)
    {
        builder.ToTable("inquiries");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(i => i.SenderName).HasMaxLength(100).IsRequired();
        builder.Property(i => i.SenderEmail).HasMaxLength(254).IsRequired();
        builder.Property(i => i.Message).HasMaxLength(3000).IsRequired();
        builder.HasIndex(i => new { i.ProfileId, i.CreatedAt });
    }
}
