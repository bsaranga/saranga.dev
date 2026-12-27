namespace Saranga.Models;

/// <summary>A shelf item that sits beside posts in the writing lists.</summary>
public sealed record CuratedItem(string Title, string Url, string Kind, string Summary);
