namespace Saranga.Models;

/// <summary>
/// What the writing lists show: the newest post as a lead card, the rest as a
/// list, and curated shelf items alongside them. Splits are computed here so the
/// template never does arithmetic.
/// </summary>
public sealed record WritingListModel(IReadOnlyList<Document> Posts, IReadOnlyList<CuratedItem> Curated)
{
    public Document? Lead => Posts.Count > 0 ? Posts[0] : null;

    public IReadOnlyList<Document> Rest => Posts.Count > 1 ? Posts.Skip(1).ToList() : [];

    public bool HasMore => Rest.Count > 0 || Curated.Count > 0;
}
