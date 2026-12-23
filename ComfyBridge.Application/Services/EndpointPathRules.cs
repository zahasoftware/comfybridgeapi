using System.Text.RegularExpressions;

namespace ComfyBridge.Application.Services;

public static partial class EndpointPathRules
{
    public const int MinLength = 2;
    public const int MaxLength = 64;

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "default", "endpoints", "templates", "jobs", "uploads", "workflow", "workflows",
        "api", "openapi", "api-explorer"
    };

    public static string Normalize(string? path) => (path ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>Returns null when the (normalized) path is valid, otherwise a user-facing error.</summary>
    public static string? Validate(string normalizedPath)
    {
        if (normalizedPath.Length < MinLength || normalizedPath.Length > MaxLength)
        {
            return $"Path must be between {MinLength} and {MaxLength} characters.";
        }

        if (!PathPattern().IsMatch(normalizedPath))
        {
            return "Path may only contain lowercase letters, digits, '-' and '_', and must start with a letter or digit.";
        }

        if (Reserved.Contains(normalizedPath))
        {
            return $"'{normalizedPath}' is a reserved path.";
        }

        return null;
    }

    /// <summary>Suggests a valid path from a display name.</summary>
    public static string Slugify(string? name)
    {
        var slug = SlugInvalidChars().Replace((name ?? string.Empty).Trim().ToLowerInvariant(), "-").Trim('-', '_');
        return slug.Length > MaxLength ? slug[..MaxLength].Trim('-', '_') : slug;
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]*$")]
    private static partial Regex PathPattern();

    [GeneratedRegex("[^a-z0-9_]+")]
    private static partial Regex SlugInvalidChars();
}
