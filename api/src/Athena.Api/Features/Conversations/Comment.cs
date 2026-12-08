using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Athena.Api.Features.Conversations;

public enum CommentStatus
{
    Visible,

    /// <summary>Vom Kuenstler oder Admin ausgeblendet; nur der Kuenstler sieht den Kommentar noch.</summary>
    Hidden,

    /// <summary>Geloescht: der Text ist leer. Der Eintrag bleibt nur, solange er sichtbare Antworten traegt.</summary>
    Deleted,
}

/// <summary>
/// Ein Kommentar auf einem Profil (WorkId leer) oder auf einem Werk. ProfileId ist immer das Profil, dem das Ziel gehoert;
/// so findet der Kuenstler alle Kommentare mit einer Abfrage. Antworten gibt es nur eine Ebene tief (ParentId zeigt auf einen Hauptkommentar).
/// Es wird keine IP-Adresse gespeichert.
/// </summary>
public sealed class Comment
{
    public Guid Id { get; set; }

    /// <summary>Autor. Leer, wenn das Konto geloescht wurde: der Kommentar bleibt anonymisiert ("Deleted user").</summary>
    public Guid? AuthorUserId { get; set; }

    public Guid ProfileId { get; set; }

    public Guid? WorkId { get; set; }

    public Guid? ParentId { get; set; }

    public string Body { get; set; } = "";

    public CommentStatus Status { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? EditedAt { get; set; }

    /// <summary>Wann der Kuenstler den Kommentar im Posteingang gesehen hat (leer = neu).</summary>
    public DateTimeOffset? SeenByOwnerAt { get; set; }
}

/// <summary>Meldung eines Kommentars durch einen Nutzer. Je Nutzer und Kommentar hoechstens eine.</summary>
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

/// <summary>Anfrage eines Besuchers an einen Kuenstler. Die Absender-Adresse geht nur an den Kuenstler.</summary>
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
