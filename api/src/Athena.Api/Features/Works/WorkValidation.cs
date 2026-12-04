namespace Athena.Api.Features.Works;

public sealed record WorkRequest(
    string? Title,
    string? Description,
    string? Discipline,
    int? Year,
    string? Medium,
    string[]? Tags,
    string? Visibility,
    DateTimeOffset? PublishAt,
    string? Dimensions = null,
    string? License = null,
    string? MediaKind = null,
    string? Genre = null,
    string[]? Credits = null,
    string? Transcript = null);

public sealed record ValidatedWork(
    string Title,
    string? Description,
    string Discipline,
    int? Year,
    string? Medium,
    IReadOnlyList<string> Tags,
    WorkVisibility Visibility,
    DateTimeOffset? PublishAt,
    string? Dimensions,
    string License,
    WorkMediaKind MediaKind,
    string? Genre,
    IReadOnlyList<string> Credits,
    string? Transcript);

public static class WorkLicenses
{
    public const string AllRightsReserved = "all-rights-reserved";

    /// <summary>Erlaubte Kennungen. Die Anzeigenamen und Links liegen im Frontend.</summary>
    public static readonly IReadOnlyList<string> All =
    [
        AllRightsReserved, "cc-by", "cc-by-sa", "cc-by-nc", "cc-by-nc-sa", "cc-by-nd", "cc-by-nc-nd", "cc0",
    ];
}

public static class WorkValidation
{
    public const int TitleMaxLength = 120;
    public const int DescriptionMaxLength = 5000;
    public const int MediumMaxLength = 120;
    public const int DimensionsMaxLength = 60;
    public const int GenreMaxLength = 40;
    public const int TranscriptMaxLength = 20000;
    public const int MaxCredits = 12;
    public const int CreditMaxLength = 120;
    public const int MaxTags = 10;
    public const int TagMaxLength = 30;
    public const int AltTextMaxLength = 300;
    public const int MaxImages = 10;
    public const int MinYear = 1000;

    /// <summary>
    /// Prueft die Eingaben. Feldnamen: title, description, discipline, year, medium, dimensions, license, tags, visibility, publishAt.
    /// <paramref name="existingPublishAt"/>: der bisherige Wert beim Bearbeiten; ein unveraenderter Zeitpunkt darf in der Vergangenheit liegen.
    /// </summary>
    public static (ValidatedWork? Value, Dictionary<string, string[]> Errors) Validate(
        WorkRequest request, DateTimeOffset now, DateTimeOffset? existingPublishAt = null)
    {
        var errors = new Dictionary<string, string[]>();

        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title))
        {
            errors["title"] = ["Enter a title."];
        }
        else if (title.Length > TitleMaxLength || title.Any(char.IsControl))
        {
            errors["title"] = [$"The title must be at most {TitleMaxLength} characters long and contain no control characters."];
        }

        var description = NormalizeText(request.Description, DescriptionMaxLength, "description", "description", errors, allowNewlines: true);
        var medium = NormalizeText(request.Medium, MediumMaxLength, "medium", "medium", errors, allowNewlines: false);
        var dimensions = NormalizeText(request.Dimensions, DimensionsMaxLength, "dimensions", "dimensions", errors, allowNewlines: false);

        var genre = NormalizeText(request.Genre, GenreMaxLength, "genre", "genre", errors, allowNewlines: false);
        var transcript = NormalizeText(request.Transcript, TranscriptMaxLength, "transcript", "transcript", errors, allowNewlines: true);
        var credits = ValidateCredits(request.Credits, errors);

        var mediaKind = WorkMediaKind.Image;
        if (!string.IsNullOrWhiteSpace(request.MediaKind)
            && !Enum.TryParse(request.MediaKind.Trim(), ignoreCase: true, out mediaKind))
        {
            errors["mediaKind"] = ["Choose image or audio."];
        }

        var license = string.IsNullOrWhiteSpace(request.License) ? WorkLicenses.AllRightsReserved : request.License.Trim();
        if (!WorkLicenses.All.Contains(license))
        {
            errors["license"] = ["Choose a license from the list."];
        }

        var discipline = request.Discipline?.Trim();
        if (string.IsNullOrEmpty(discipline) || discipline.Length > 40
            || !discipline.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-'))
        {
            errors["discipline"] = ["Choose a discipline."];
        }

        if (request.Year is { } year && (year < MinYear || year > now.Year + 1))
        {
            errors["year"] = [$"Enter a year between {MinYear} and {now.Year + 1}."];
        }

        var tags = ValidateTags(request.Tags, errors);

        var visibility = WorkVisibility.Draft;
        if (!string.IsNullOrWhiteSpace(request.Visibility)
            && !Enum.TryParse(request.Visibility.Trim(), ignoreCase: true, out visibility))
        {
            errors["visibility"] = ["Choose draft, public or private."];
        }

        DateTimeOffset? publishAt = request.PublishAt;
        if (publishAt is not null)
        {
            if (visibility != WorkVisibility.Draft)
            {
                errors["publishAt"] = ["A publication date is only possible for drafts."];
            }
            else if (publishAt <= now && publishAt != existingPublishAt)
            {
                errors["publishAt"] = ["The publication date must be in the future."];
            }
        }

        if (errors.Count > 0)
        {
            return (null, errors);
        }

        return (new ValidatedWork(title!, description, discipline!, request.Year, medium, tags, visibility, publishAt, dimensions, license, mediaKind, genre, credits, transcript), errors);
    }

    public static string? NormalizeAltText(string? text, out string? error)
    {
        error = null;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        if (trimmed.Length > AltTextMaxLength || trimmed.Any(char.IsControl))
        {
            error = $"The description must be at most {AltTextMaxLength} characters long and contain no control characters.";
            return null;
        }

        return trimmed;
    }

    private static string? NormalizeText(
        string? text, int maxLength, string field, string noun, Dictionary<string, string[]> errors, bool allowNewlines)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var normalized = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        if (normalized.Length > maxLength)
        {
            errors[field] = [$"The {noun} must be at most {maxLength} characters long."];
            return null;
        }

        if (normalized.Any(c => char.IsControl(c) && !(allowNewlines && (c == '\n' || c == '\t'))))
        {
            errors[field] = [$"The {noun} contains invalid characters."];
            return null;
        }

        return normalized;
    }

    private static List<string> ValidateCredits(string[]? credits, Dictionary<string, string[]> errors)
    {
        var result = new List<string>();
        if (credits is null || credits.Length == 0)
        {
            return result;
        }

        if (credits.Length > MaxCredits)
        {
            errors["credits"] = [$"Add at most {MaxCredits} credits."];
            return result;
        }

        foreach (var raw in credits)
        {
            var line = raw?.Trim();
            if (string.IsNullOrEmpty(line))
            {
                continue; // leere Zeilen werden ignoriert
            }

            if (line.Length > CreditMaxLength || line.Any(char.IsControl))
            {
                errors["credits"] = [$"Each credit must be at most {CreditMaxLength} characters long."];
                return result;
            }

            result.Add(line);
        }

        return result;
    }

    private static List<string> ValidateTags(string[]? tags, Dictionary<string, string[]> errors)
    {
        var result = new List<string>();
        if (tags is null || tags.Length == 0)
        {
            return result;
        }

        if (tags.Length > MaxTags)
        {
            errors["tags"] = [$"Add at most {MaxTags} tags."];
            return result;
        }

        foreach (var raw in tags)
        {
            var tag = raw?.Trim();
            if (string.IsNullOrEmpty(tag) || tag.Length > TagMaxLength || tag.Any(char.IsControl))
            {
                errors["tags"] = [$"Each tag must be 1 to {TagMaxLength} characters long."];
                return result;
            }

            if (!result.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(tag);
            }
        }

        return result;
    }
}
