using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    /// <summary>Zeitpunkt der Zustimmung zu Nutzungsbedingungen und Datenschutzerklaerung.</summary>
    public DateTimeOffset TermsAcceptedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
