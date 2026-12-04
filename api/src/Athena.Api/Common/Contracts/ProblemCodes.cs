namespace Athena.Api.Common.Contracts;

/// <summary>
/// Stabile, maschinenlesbare Fehlercodes in ProblemDetails (Feld "code"). Clients verlassen sich auf diese Codes,
/// nie auf den (menschenlesbaren) Titel. Der Titel ist Englisch und darf sich aendern.
/// </summary>
public static class ProblemCodes
{
    public const string InvalidCredentials = "invalid_credentials";
    public const string EmailNotConfirmed = "email_not_confirmed";
    public const string NoSession = "no_session";
    public const string InvalidLink = "invalid_link";
    public const string CsrfInvalid = "csrf_invalid";
    public const string OriginForbidden = "origin_forbidden";
    public const string RateLimited = "rate_limited";
    public const string RegistrationFailed = "registration_failed";
    public const string ImageUnsupported = "image_unsupported";
    public const string ImageTooLarge = "image_too_large";
    public const string ImageTooSmall = "image_too_small";
    public const string ImageDimensionsTooLarge = "image_dimensions_too_large";
    public const string ImageCorrupt = "image_corrupt";
    public const string NoProfile = "no_profile";

    /// <summary>ProblemDetails mit Titel, Status und Code.</summary>
    public static IResult Problem(string title, int statusCode, string code) =>
        Results.Problem(
            title: title,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
