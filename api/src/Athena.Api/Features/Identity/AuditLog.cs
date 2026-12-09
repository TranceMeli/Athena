using Athena.Api.Common.Authorization;
using Athena.Api.Common.Configuration;
using Athena.Api.Common.Contracts;
using Athena.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Options;

namespace Athena.Api.Features.Identity;

/// <summary>Ein sicherheitsrelevantes Ereignis. Keine IP, keine E-Mail, keine Inhalte. Die Konto-Id hat keinen Fremdschluessel und bleibt nach einer Kontoloeschung nur als Zahl stehen.</summary>
public sealed class AuditEvent
{
    public Guid Id { get; set; }

    public DateTimeOffset At { get; set; }

    public Guid? ActorUserId { get; set; }

    public string Name { get; set; } = "";

    public string? Detail { get; set; }
}

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("audit_events");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Name).HasMaxLength(64).IsRequired();
        builder.Property(e => e.Detail).HasMaxLength(200);
        builder.HasIndex(e => e.At);
    }
}

public sealed class AuditLog(AthenaDbContext db, TimeProvider time) : IAuditLog
{
    public async Task RecordAsync(Guid? actorUserId, string name, string? detail, CancellationToken cancellationToken)
    {
        db.AuditEvents.Add(new AuditEvent
        {
            Id = Guid.CreateVersion7(),
            At = time.GetUtcNow(),
            ActorUserId = actorUserId,
            Name = name,
            Detail = detail is { Length: > 200 } ? detail[..200] : detail,
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}

public sealed record AuditEventDto(DateTimeOffset At, Guid? ActorUserId, string Name, string? Detail);

public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/audit", async (AthenaDbContext db, CancellationToken cancellationToken) =>
            Results.Ok(await db.AuditEvents.AsNoTracking().OrderByDescending(e => e.At).Take(200)
                .Select(e => new AuditEventDto(e.At, e.ActorUserId, e.Name, e.Detail)).ToListAsync(cancellationToken)))
            .WithTags("Admin")
            .RequireAuthorization(AuthPolicies.Admin);
        return app;
    }
}

/// <summary>Loescht Protokolleintraege nach der Aufbewahrungsfrist (Standard 365 Tage), einmal am Tag.</summary>
public sealed class AuditPurgeService(IServiceScopeFactory scopes, TimeProvider time, IOptions<AthenaOptions> options, ILogger<AuditPurgeService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(3), stoppingToken);
            using var timer = new PeriodicTimer(TimeSpan.FromHours(24));
            do
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<AthenaDbContext>();
                    var cutoff = time.GetUtcNow().AddDays(-options.Value.Retention.AuditDays);
                    await db.AuditEvents.Where(e => e.At < cutoff).ExecuteDeleteAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Purging the audit log failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // Herunterfahren
        }
    }
}
