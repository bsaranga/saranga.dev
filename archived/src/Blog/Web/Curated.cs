namespace Saranga.Web;

/// <summary>Curated shelf items that sit beside posts in the writing lists.</summary>
public static class Curated
{
    public static readonly IReadOnlyList<object> All =
    [
        new
        {
            Title = "Learning Resources Hall of Fame",
            Url = "/lrhof",
            Kind = "Curated",
            Summary = "A short shelf of material that actually levels you up.",
        },
    ];
}
