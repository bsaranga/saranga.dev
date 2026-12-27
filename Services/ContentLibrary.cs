using System.Text.RegularExpressions;
using Saranga.Models;

namespace Saranga.Services;

/// <summary>
/// Loads pages and posts from <c>content/</c> once at startup. Front matter is
/// <c><meta name="… " content="…"></c> tags; the rest of the file is the Liquid body.
/// </summary>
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

    public IReadOnlyList<Document> Pages => _pages.Values.ToList();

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

        foreach (var file in Directory.EnumerateFiles(dir, "*.liquid", SearchOption.TopDirectoryOnly).Order())
        {
            var slug = Path.GetFileNameWithoutExtension(file);
            yield return Parse(file, slug, requireDate);
        }
    }

    private static Document Parse(string file, string slug, bool requireDate)
    {
        var text = File.ReadAllText(file);

        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in MetaTag().Matches(text))
        {
            meta[m.Groups["name"].Value] = Unescape(m.Groups["content"].Value);
        }

        if (meta.Count == 0)
        {
            throw new InvalidOperationException($"{file}: missing front matter (<meta name=\"…\" content=\"…\">)");
        }

        // The body is whatever is left after the meta tags — authored in Liquid.
        var body = MetaTag().Replace(text, "").Trim('\n', '\r');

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

    private static string Unescape(string value)
    {
        const string Amp = "&" + "amp;";
        const string Quot = "&" + "quot;";
        return value.Replace(Quot, "\"", StringComparison.Ordinal)
                    .Replace(Amp, "&", StringComparison.Ordinal);
    }

    [GeneratedRegex(
        "<meta\\s+name=\"(?<name>[^\"]+)\"\\s+content=\"(?<content>[^\"]*)\"\\s*/?>",
        RegexOptions.CultureInvariant)]
    private static partial Regex MetaTag();
}
