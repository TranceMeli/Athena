using System.Globalization;
using System.Text;

namespace Athena.Api.Features.Works;

public static class SlugGenerator
{
    public const int MaxLength = 60;

    /// <summary>Kleinbuchstaben, Ziffern und Bindestriche. Akzente werden entfernt ("Café" wird "cafe"), Sonderzeichen werden zu "-".</summary>
    public static string Create(string title)
    {
        var decomposed = title.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasDash = true; // fuehrende Bindestriche vermeiden

        foreach (var c in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var lower = char.ToLowerInvariant(c);
            if (lower is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                builder.Append(lower);
                lastWasDash = false;
            }
            else if (!lastWasDash)
            {
                builder.Append('-');
                lastWasDash = true;
            }
        }

        var slug = builder.ToString().Trim('-');
        if (slug.Length > MaxLength)
        {
            slug = slug[..MaxLength].Trim('-');
        }

        return slug.Length == 0 ? "work" : slug;
    }

    /// <summary>
    /// Adressteile, die unter /@name/ eine eigene Bedeutung haben (Sammlungen und Serien liegen unter /@name/c/...).
    /// Ein Werk bekommt nie diesen Slug.
    /// </summary>
    public static readonly IReadOnlySet<string> Reserved = new HashSet<string> { "c" };

    /// <summary>Haengt bei Kollisionen -2, -3, ... an, bis der Slug frei ist.</summary>
    public static string MakeUnique(string baseSlug, ISet<string> taken)
    {
        if (!taken.Contains(baseSlug) && !Reserved.Contains(baseSlug))
        {
            return baseSlug;
        }

        for (var n = 2; ; n++)
        {
            var candidate = $"{baseSlug}-{n}";
            if (!taken.Contains(candidate))
            {
                return candidate;
            }
        }
    }
}
