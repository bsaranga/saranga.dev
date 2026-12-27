namespace Saranga.Models;

/// <summary>
/// A document on disk: a Liquid file whose front matter is a run of
/// <c><meta></c> tags, then the body template.
/// <code>
/// <meta name="title" content="Resume — saranga.dev">
/// <meta name="description" content="...">
///
/// <p>Body can use Liquid.</p>
/// </code>
/// Posts may also carry date, lede, minutes, and summary.
/// Display strings are computed here so templates stay free of formatting logic.
/// </summary>
public sealed record Document(
    string Slug,
    string Title,
    string Description,
    string BodyLiquid,
    DateOnly? Date = null,
    string? Lede = null,
    int? Minutes = null,
    string? Summary = null)
{
    /// <summary>The evaluated body. Empty until the Liquid source is rendered per request.</summary>
    public string BodyHtml { get; init; } = "";

    public string Url => Date is null ? $"/{Slug}" : $"/blog/{Slug}";

    /// <summary>Human date, e.g. "February 29, 2024".</summary>
    public string? DateDisplay =>
        Date?.ToString("MMMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Machine-readable date for <time datetime>.</summary>
    public string? DateMachine => Date?.ToString("yyyy-MM-dd");

    /// <summary>What a list shows when there is no summary.</summary>
    public string SummaryOrLede => Summary ?? Lede ?? "";
}
