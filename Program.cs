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
        new WritingListModel(content.Posts, Curated.All),
        title: "saranga.dev",
        description: "Notes on shipping software that lasts. Opinionated where it matters."));

app.MapGet("/blog", (ContentLibrary content) =>
    Page.View(
        "blog/index",
        new WritingListModel(content.Posts, Curated.All),
        title: "Writing — saranga.dev",
        description: "Essays on software, product, and craft."));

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

app.MapGet("/{slug}", async (string slug, ContentLibrary content, ViewRenderer views) =>
{
    var page = content.Page(slug);
    if (page is null) return NotFound();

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

/// <summary>Content is Liquid: evaluate the body template, then hand the HTML to the view.</summary>
static async Task<Document> RenderAsync(ViewRenderer views, Document doc) =>
    doc with { BodyHtml = await views.RenderSourceAsync(doc.BodyLiquid, doc) };
