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
    public const string TooManyImages = "too_many_images";
    public const string Conflict = "conflict";
    public const string AudioUnsupported = "audio_unsupported";
    public const string AudioTooLarge = "audio_too_large";
    public const string AudioCorrupt = "audio_corrupt";
    public const string AudioTooShort = "audio_too_short";
    public const string WrongMediaKind = "wrong_media_kind";
    public const string LimitReached = "limit_reached";
    public const string CannotFollowSelf = "cannot_follow_self";
    public const string CommentsDisabled = "comments_disabled";
    public const string InvalidParent = "invalid_parent";
    public const string StorageLimitReached = "storage_limit_reached";
    public const string MfaRequired = "mfa_required";
    public const string InvalidMfaCode = "invalid_mfa_code";

    /// <summary>ProblemDetails mit Titel, Status und Code.</summary>
    public static IResult Problem(string title, int statusCode, string code) =>
        Results.Problem(
            title: title,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = code });

    /// <summary>422-Antwort fuer abgelehnte Bilder: Fehler am Feld "file" plus stabiler Code.</summary>
    public static IResult ImageProblem(ImageError error, string? message = null)
    {
        var (code, text) = error switch
        {
            ImageError.QuotaExceeded => (StorageLimitReached, "Your storage is full. Delete files you no longer need."),
            ImageError.Unsupported => (ImageUnsupported, "Only JPEG, PNG and WebP images are supported."),
            ImageError.TooLarge => (ImageTooLarge, "The image file is too large."),
            ImageError.TooSmall => (ImageTooSmall, "The image is too small."),
            ImageError.DimensionsTooLarge => (ImageDimensionsTooLarge, "The image has too many pixels."),
            _ => (ImageCorrupt, "The image could not be read."),
        };

        return Results.ValidationProblem(
            new Dictionary<string, string[]> { ["file"] = [message ?? text] },
            extensions: new Dictionary<string, object?> { ["code"] = code });
    }

    /// <summary>Fehler am Feld "file" fuer abgelehnte Audiodateien.</summary>
    public static IResult AudioProblem(AudioError error)
    {
        var (code, text) = error switch
        {
            AudioError.QuotaExceeded => (StorageLimitReached, "Your storage is full. Delete files you no longer need."),
            AudioError.Unsupported => (AudioUnsupported, "Only MP3 and WAV files are supported."),
            AudioError.TooLarge => (AudioTooLarge, "The audio file is too large."),
            AudioError.TooShort => (AudioTooShort, "The audio file is too short."),
            _ => (AudioCorrupt, "The audio file could not be read."),
        };

        return Results.ValidationProblem(
            new Dictionary<string, string[]> { ["file"] = [text] },
            extensions: new Dictionary<string, object?> { ["code"] = code });
    }
}
