using Microsoft.EntityFrameworkCore;

namespace Athena.Api.Infrastructure.Persistence;

/// <summary>
/// Gemeinsamer Datenbankkontext. Die Entitaeten kommen modulweise ab Phase 1 dazu
/// (Identity, Profiles, Works, ...), siehe docs/uml/01-domain-model.puml.
/// </summary>
public sealed class AthenaDbContext(DbContextOptions<AthenaDbContext> options) : DbContext(options);
