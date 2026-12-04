namespace Athena.Api.Features.Profiles;

public sealed record ProfileLinkDto(string? Label, string? Url);

public sealed record UpdateProfileRequest(
    string? DisplayName,
    string? Bio,
    string[]? Disciplines,
    ProfileLinkDto[]? Links,
    bool? CommentsEnabled);

/// <summary>Geprueftes und bereinigtes Ergebnis einer Profilaenderung.</summary>
public sealed record ValidatedProfile(
    string DisplayName,
    string? Bio,
    IReadOnlyList<string> Disciplines,
    IReadOnlyList<ProfileLinkDto> Links,
    bool? CommentsEnabled);

public static class ProfileValidation
{
    public const int BioMaxLength = 2000;
    public const int MaxDisciplines = 8;
    public const int MaxLinks = 8;
    public const int LinkLabelMaxLength = 40;
    public const int LinkUrlMaxLength = 500;
    private const int DisciplineSlugMaxLength = 40;

    /// <summary>
    /// Prueft die Eingaben. Gibt entweder das bereinigte Ergebnis oder Fehler je Feld zurueck.
    /// Feldnamen: displayName, bio, disciplines, links, links[0].label, links[0].url.
    /// </summary>
    public static (ValidatedProfile? Value, Dictionary<string, string[]> Errors) Validate(UpdateProfileRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var displayNameErrors = UsernamePolicy.ValidateDisplayName(request.DisplayName);
        if (displayNameErrors.Length > 0)
        {
            errors["displayName"] = displayNameErrors;
        }

        var bio = NormalizeBio(request.Bio, errors);
        var disciplines = ValidateDisciplines(request.Disciplines, errors);
        var links = ValidateLinks(request.Links, errors);

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        return (new ValidatedProfile(request.DisplayName!.Trim(), bio, disciplines, links, request.CommentsEnabled), errors);
    }

    private static string? NormalizeBio(string? bio, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(bio))
        {
            return null;
        }

        var normalized = bio.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (normalized.Length > BioMaxLength)
        {
            errors["bio"] = [$"The bio must be at most {BioMaxLength} characters long."];
            return null;
        }

        if (normalized.Any(c => char.IsControl(c) && c != '\n' && c != '\t'))
        {
            errors["bio"] = ["The bio contains invalid characters."];
            return null;
        }

        return normalized;
    }

    private static List<string> ValidateDisciplines(string[]? slugs, Dictionary<string, string[]> errors)
    {
        var result = new List<string>();
        if (slugs is null || slugs.Length == 0)
        {
            return result;
        }

        if (slugs.Length > MaxDisciplines)
        {
            errors["disciplines"] = [$"Choose at most {MaxDisciplines} disciplines."];
            return result;
        }

        foreach (var raw in slugs)
        {
            var slug = raw?.Trim();
            if (string.IsNullOrEmpty(slug) || slug.Length > DisciplineSlugMaxLength
                || !slug.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
            {
                errors["disciplines"] = ["One of the disciplines is invalid."];
                return result;
            }

            if (!result.Contains(slug))
            {
                result.Add(slug);
            }
        }

        return result;
    }

    private static List<ProfileLinkDto> ValidateLinks(ProfileLinkDto[]? links, Dictionary<string, string[]> errors)
    {
        var result = new List<ProfileLinkDto>();
        if (links is null || links.Length == 0)
        {
            return result;
        }

        if (links.Length > MaxLinks)
        {
            errors["links"] = [$"Add at most {MaxLinks} links."];
            return result;
        }

        for (var i = 0; i < links.Length; i++)
        {
            var label = links[i]?.Label?.Trim();
            var url = links[i]?.Url?.Trim();

            if (string.IsNullOrEmpty(label))
            {
                errors[$"links[{i}].label"] = ["Enter a label for the link."];
            }
            else if (label.Length > LinkLabelMaxLength || label.Any(char.IsControl))
            {
                errors[$"links[{i}].label"] = [$"The label must be at most {LinkLabelMaxLength} characters long and contain no control characters."];
            }

            if (!TryNormalizeUrl(url, out var normalized, out var urlError))
            {
                errors[$"links[{i}].url"] = [urlError!];
            }

            if (!errors.ContainsKey($"links[{i}].label") && !errors.ContainsKey($"links[{i}].url"))
            {
                result.Add(new ProfileLinkDto(label, normalized));
            }
        }

        return result;
    }

    /// <summary>Nur absolute https-Adressen ohne Zugangsdaten (kein javascript:, data:, http:, user:pass@).</summary>
    internal static bool TryNormalizeUrl(string? url, out string normalized, out string? error)
    {
        normalized = "";
        error = null;

        if (string.IsNullOrEmpty(url))
        {
            error = "Enter a web address.";
            return false;
        }

        if (url.Length > LinkUrlMaxLength)
        {
            error = $"The address must be at most {LinkUrlMaxLength} characters long.";
            return false;
        }

        if (url.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))
            || !Uri.TryCreate(url, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrEmpty(uri.Host)
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            error = "Enter a valid https:// web address.";
            return false;
        }

        normalized = uri.AbsoluteUri;
        return normalized.Length <= LinkUrlMaxLength;
    }
}
