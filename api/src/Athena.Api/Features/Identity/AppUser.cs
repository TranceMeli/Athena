using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    /// <summary>Time of consent to the terms of use and the privacy policy.</summary>
    public DateTimeOffset TermsAcceptedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
