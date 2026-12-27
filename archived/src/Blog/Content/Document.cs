namespace Saranga.Content;

/// <summary>
/// A document on disk: front-matter keys, then HTML body.
/// <code>
/// title: About — saranga.dev
/// description: ...
/// ---
/// <p>body</p>
/// </code>
/// Posts may also carry date, lede, and minutes.
/// </summary>
public sealed record Document(
    string Slug,
    string Title,
    string Description,
    string BodyHtml,
    DateOnly? Date = null,
    string? Lede = null,
    int? Minutes = null,
    string? Summary = null)
{
    public string Url => Date is null ? $"/{Slug}" : $"/blog/{Slug}";
}
