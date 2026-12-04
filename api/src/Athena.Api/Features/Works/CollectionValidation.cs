namespace Athena.Api.Features.Works;

public sealed record CollectionRequest(
    string? Kind,
    string? Title,
    string? Description,
    string? Visibility,
    DateTimeOffset? PublishAt);

public sealed record ValidatedCollection(
    CollectionKind Kind,
    string Title,
    string? Description,
    WorkVisibility Visibility,
    DateTimeOffset? PublishAt);

public sealed record CollectionWorksRequest(Guid[]? WorkIds);

public static class CollectionValidation
{
    public const int TitleMaxLength = 120;
    public const int DescriptionMaxLength = 2000;
    public const int MaxWorks = 100;

    /// <summary>Prueft die Eingaben. Feldnamen: kind, title, description, visibility, publishAt.</summary>
    public static (ValidatedCollection? Value, Dictionary<string, string[]> Errors) Validate(
        CollectionRequest request, DateTimeOffset now, DateTimeOffset? existingPublishAt = null)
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

        string? description = null;
        if (!string.IsNullOrWhiteSpace(request.Description))
        {
            description = request.Description.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            if (description.Length > DescriptionMaxLength)
            {
                errors["description"] = [$"The description must be at most {DescriptionMaxLength} characters long."];
            }
            else if (description.Any(c => char.IsControl(c) && c != '\n' && c != '\t'))
            {
                errors["description"] = ["The description contains invalid characters."];
            }
        }

        var kind = CollectionKind.Collection;
        if (!string.IsNullOrWhiteSpace(request.Kind) && !Enum.TryParse(request.Kind.Trim(), ignoreCase: true, out kind))
        {
            errors["kind"] = ["Choose collection or series."];
        }

        var visibility = WorkVisibility.Draft;
        if (!string.IsNullOrWhiteSpace(request.Visibility)
            && !Enum.TryParse(request.Visibility.Trim(), ignoreCase: true, out visibility))
        {
            errors["visibility"] = ["Choose draft, public or private."];
        }

        if (request.PublishAt is { } publishAt)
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

        return (new ValidatedCollection(kind, title!, description, visibility, request.PublishAt), errors);
    }
}
