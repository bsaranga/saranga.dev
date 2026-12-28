using Microsoft.Extensions.FileProviders;
using Saranga.Models;
using Saranga.Rendering;
using Saranga.Services;

// Endpoint → ViewResult → ViewRenderer → FluidTemplateEngine → HTML.
// No controllers, no JSON. Every endpoint returns a navigable HTML document;
// content itself is authored as Liquid and evaluated on the way to the layout.

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.AddSingleton<ITemplateEngine>(sp =>
{
    var env = sp.GetRequiredService<IWebHostEnvironment>();
    var views = new PhysicalFileProvider(Path.Combine(env.ContentRootPath, "Views"));
    return new FluidTemplateEngine(views, cache: !env.IsDevelopment());
});
builder.Services.AddSingleton<ViewRenderer>();
builder.Services.AddSingleton(sp =>
{
    var env = sp.GetRequiredService<IWebHostEnvironment>();
    return new ContentLibrary(Path.Combine(env.ContentRootPath, "content"));
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
}

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(Path.Combine(app.Environment.ContentRootPath, "static")),
    RequestPath = "/static",
});

app.MapGet("/", (ContentLibrary content) =>
    Page.View(
        "home",
        new WritingListModel(content.Posts),
        title: "saranga.dev",
        description: "Notes on shipping software that lasts. Opinionated where it matters."));

app.MapGet("/blog", (ContentLibrary content) =>
    Page.View(
        "blog/index",
        new WritingListModel(content.Posts),
        title: "Writing — saranga.dev",
        description: "Essays on software, product, and craft."));

// Theme preference. The switcher links point here — real URLs that work with or
// without htmx. htmx gets the new switcher fragment (the page re-themes via the
// :root:has(.theme[data-theme]) rules in site.css); a plain follow of the link
// sets the cookie and lands back on the page it came from.
app.MapGet("/theme/{step}", (HttpContext http, string step) =>
{
    var theme = step.Equals("dark", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
    http.Response.Cookies.Append(ThemePreference.CookieName, theme, ThemePreference.Cookie);

    if (!string.Equals(http.Request.Headers["HX-Request"], "true", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Redirect(ReturnPath(http.Request));
    }

    return Page.View(
        "partials/theme",
        layout: null,
        extras: new Dictionary<string, object?> { ["theme"] = theme });
});

app.MapGet("/blog/{slug}", async (string slug, ContentLibrary content, ViewRenderer views) =>
{
    var post = content.Post(slug);
    if (post is null) return NotFound();

    var doc = await RenderAsync(views, post);
    return Page.View(
        "blog/post",
        new PostModel(doc),
        title: $"{doc.Title} — saranga.dev",
        description: doc.Description);
});

app.MapGet("/{slug}", async (HttpContext http, string slug, ContentLibrary content, ViewRenderer views) =>
{
    var page = content.Page(slug);
    if (page is null) return NotFound();

    http.Response.Headers.Vary = "Accept";

    // A page can carry a PDF twin (static/{slug}.pdf — see deploy/make-resume-pdf.sh).
    var pdf = PdfTwin(http.Request, slug);
    if (pdf is not null) return pdf;

    var doc = await RenderAsync(views, page);
    return Page.View("page", new PageModel(doc), title: doc.Title, description: doc.Description);
});

app.Map("/error", () => Page.View(
    "errors/500", null, title: "Something went wrong — saranga.dev", statusCode: 500));

app.MapFallback(() => NotFound());

app.Run();

static ViewResult NotFound() =>
    Page.View(
        "errors/404",
        null,
        title: "Not found — saranga.dev",
        description: "That page isn't here.",
        statusCode: 404);

/// <summary>The PDF twin of a page when the client prefers PDF and one was built.</summary>
static IResult? PdfTwin(HttpRequest request, string slug)
{
    if (!PrefersPdf(request)) return null;

    var env = request.HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
    var path = Path.Combine(env.ContentRootPath, "static", $"{slug}.pdf");
    return File.Exists(path) ? Results.File(path, "application/pdf") : null;
}

/// <summary>
/// True when Accept ranks application/pdf above text/html. The header is
/// matched as media ranges, so */* and application/* count for PDF too;
/// absence and ties go to HTML.
/// </summary>
static bool PrefersPdf(HttpRequest request)
{
    var accept = request.GetTypedHeaders().Accept;
    if (accept is null || accept.Count == 0) return false;

    double html = 0, pdf = 0;
    foreach (var entry in accept)
    {
        var quality = entry.Quality ?? 1;
        var media = entry.MediaType.Value;

        if (string.Equals(media, "application/pdf", StringComparison.OrdinalIgnoreCase)) pdf = Math.Max(pdf, quality);
        else if (string.Equals(media, "text/html", StringComparison.OrdinalIgnoreCase)) html = Math.Max(html, quality);
        else if (string.Equals(media, "text/*", StringComparison.OrdinalIgnoreCase)) html = Math.Max(html, quality);
        else if (string.Equals(media, "application/*", StringComparison.OrdinalIgnoreCase)) pdf = Math.Max(pdf, quality);
        else if (string.Equals(media, "*/*", StringComparison.OrdinalIgnoreCase))
        {
            html = Math.Max(html, quality);
            pdf = Math.Max(pdf, quality);
        }
    }

    return pdf > html;
}

/// <summary>Content is Liquid: evaluate the body template, then hand the HTML to the view.</summary>
static async Task<Document> RenderAsync(ViewRenderer views, Document doc) =>
    doc with { BodyHtml = await views.RenderSourceAsync(doc.BodyLiquid, doc) };

/// <summary>Where a non-htmx theme change should land: the page it came from.</summary>
static string ReturnPath(HttpRequest request)
{
    var referer = request.Headers.Referer.ToString();
    return Uri.TryCreate(referer, UriKind.Absolute, out var uri) && uri.Host == request.Host.Host
        ? uri.PathAndQuery
        : "/";
}
