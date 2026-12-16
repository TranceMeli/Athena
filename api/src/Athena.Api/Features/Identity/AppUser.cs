using Microsoft.AspNetCore.Identity;

namespace Athena.Api.Features.Identity;

public sealed class AppUser : IdentityUser<Guid>
{
    /// <summary>Time of consent to the terms of use and the privacy policy.</summary>
    public DateTimeOffset TermsAcceptedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Time step (30 s) of the last accepted authenticator code. A code of the same or an earlier
    /// step is rejected, so that an intercepted code cannot be used again (RFC 6238, section 5.2).
    /// </summary>
    public long? LastTotpStep { get; set; }
}
