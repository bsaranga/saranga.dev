namespace Saranga.Rendering;

/// <summary>
/// What an endpoint returns to send an HTML page. The page is rendered fully in
/// memory before anything is written, so a template error becomes a clean 500.
/// </summary>
public sealed class ViewResult(string view, object? model = null) : IResult
{
    /// <summary>Layout template name; null renders the view alone.</summary>
    public string? Layout { get; init; } = "_layout";
    public string? Title { get; init; }
    public string? Description { get; init; }
    public int StatusCode { get; init; } = StatusCodes.Status200OK;

    /// <summary>Overrides for the top-level variables, merged over the defaults.</summary>
    public IReadOnlyDictionary<string, object?>? Extras { get; init; }

    public async Task ExecuteAsync(HttpContext http)
    {
        // Top-level variables every template can read.
        var extras = new Dictionary<string, object?>
        {
            ["title"] = Title ?? "saranga.dev",
            ["description"] = Description ?? "",
            ["year"] = DateTimeOffset.UtcNow.Year,
            ["path"] = http.Request.Path.Value,
            ["theme"] = ThemePreference.Read(http.Request),
        };

        if (Extras is not null)
        {
            foreach (var (key, value) in Extras) extras[key] = value;
        }

        var renderer = http.RequestServices.GetRequiredService<ViewRenderer>();
        var html = await renderer.RenderAsync(view, model, Layout, extras);

        http.Response.StatusCode = StatusCode;
        http.Response.ContentType = "text/html; charset=utf-8";
        await http.Response.WriteAsync(html, http.RequestAborted);
    }
}

/// <summary>
/// The reader's colour-theme choice, carried in a cookie. Empty means no choice
/// yet — the page follows the system (see the :root:has() rules in site.css).
/// </summary>
public static class ThemePreference
{
    public const string CookieName = "theme";

    public static readonly CookieOptions Cookie = new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        MaxAge = TimeSpan.FromDays(365),
        IsEssential = true,
    };

    public static string Read(HttpRequest request) =>
        request.Cookies.TryGetValue(CookieName, out var value) && value is "light" or "dark"
            ? value
            : "";
}

/// <summary>Shorthand for endpoints: <c>return Page.View("home", model, "saranga.dev");</c></summary>
public static class Page
{
    /// <param name="layout">Layout template name; pass <c>null</c> to render the view alone — no layout at all.</param>
    public static ViewResult View(
        string view,
        object? model = null,
        string? title = null,
        string? description = null,
        string? layout = "_layout",
        int statusCode = StatusCodes.Status200OK,
        IReadOnlyDictionary<string, object?>? extras = null) =>
        new(view, model)
        {
            Title = title,
            Description = description,
            Layout = layout,
            StatusCode = statusCode,
            Extras = extras,
        };
}
