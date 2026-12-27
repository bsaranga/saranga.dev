using System.Text.RegularExpressions;

namespace Saranga.Content;

/// <summary>Loads pages and posts from <c>content/</c> once at startup.</summary>
public sealed partial class ContentLibrary
{
    private readonly Dictionary<string, Document> _pages;
    private readonly List<Document> _posts;

    public ContentLibrary(string contentRoot)
    {
        _pages = LoadDirectory(Path.Combine(contentRoot, "pages"), requireDate: false)
            .ToDictionary(p => p.Slug, StringComparer.OrdinalIgnoreCase);

        _posts = LoadDirectory(Path.Combine(contentRoot, "posts"), requireDate: true)
            .OrderByDescending(p => p.Date)
            .ToList();
    }

    public IReadOnlyList<Document> Posts => _posts;

    public Document? Page(string slug) =>
        _pages.TryGetValue(slug, out var page) ? page : null;

    public Document? Post(string slug) =>
        _posts.FirstOrDefault(p => p.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<Document> LoadDirectory(string dir, bool requireDate)
    {
        if (!Directory.Exists(dir))
        {
            yield break;
        }

        foreach (var file in Directory.EnumerateFiles(dir, "*.html", SearchOption.TopDirectoryOnly).Order())
        {
            var slug = Path.GetFileNameWithoutExtension(file);
            yield return Parse(file, slug, requireDate);
        }
    }

    private static Document Parse(string file, string slug, bool requireDate)
    {
        var text = File.ReadAllText(file);
        var match = FrontMatter().Match(text);

        if (!match.Success)
        {
            throw new InvalidOperationException($"{file}: missing front matter (key: value lines, then ---)");
        }

        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in match.Groups["meta"].Value.Split('\n'))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            var colon = trimmed.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            meta[trimmed[..colon].Trim()] = trimmed[(colon + 1)..].Trim();
        }

        static string Require(Dictionary<string, string> map, string key, string file)
        {
            if (!map.TryGetValue(key, out var value) || value.Length == 0)
            {
                throw new InvalidOperationException($"{file}: front matter missing '{key}'");
            }

            return value;
        }

        var title = Require(meta, "title", file);
        var description = Require(meta, "description", file);
        var body = match.Groups["body"].Value.Trim('\n', '\r');

        DateOnly? date = null;
        string? lede = null;
        int? minutes = null;
        string? summary = null;

        if (meta.TryGetValue("date", out var dateText))
        {
            date = DateOnly.Parse(dateText);
        }
        else if (requireDate)
        {
            throw new InvalidOperationException($"{file}: posts require 'date' in front matter");
        }

        if (meta.TryGetValue("lede", out var ledeText))
        {
            lede = ledeText;
        }

        if (meta.TryGetValue("minutes", out var minutesText))
        {
            minutes = int.Parse(minutesText);
        }

        if (meta.TryGetValue("summary", out var summaryText))
        {
            summary = summaryText;
        }

        return new Document(slug, title, description, body, date, lede, minutes, summary);
    }

    [GeneratedRegex(
        "\\A(?<meta>[\\s\\S]*?)\\r?\\n---\\r?\\n(?<body>[\\s\\S]*)\\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex FrontMatter();
}
