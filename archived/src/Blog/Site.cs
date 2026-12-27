using Microsoft.AspNetCore.Http;
using Saranga.Content;
using Saranga.Http;
using Saranga.Templating;
using Saranga.Web;

namespace Saranga;

/// <summary>
/// The application server. One entry point: map the request, write the result.
/// Static files, canonical redirects, controllers — no middleware pipeline.
/// </summary>
public sealed class Site
{
    private readonly Router _router = new();
    private readonly ViewRenderer _views;
    private readonly ContentLibrary _content;
    private readonly string _publicRoot;
    private readonly string _cssBundlePath;
    private readonly HomeController _home;
    private readonly WritingController _writing;
    private readonly PagesController _pages;

    public Site(string siteRoot)
    {
        _views = new ViewRenderer(Path.Combine(siteRoot, "templates"));
        _content = new ContentLibrary(Path.Combine(siteRoot, "content"));
        _publicRoot = Path.Combine(siteRoot, "public");
        _cssBundlePath = Path.Combine(_publicRoot, "styles.css");

        _home = new HomeController(_views, _content);
        _writing = new WritingController(_views, _content);
        _pages = new PagesController(_views, _content);

        MapRoutes();
    }

    public async Task HandleAsync(HttpContext context)
    {
        var request = context.Request;
        var path = request.Path.Value ?? "/";

        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            return;
        }

        // Canonical URLs: /about.html → /about, /blog/index.html → /blog/
        if (TryCanonicalRedirect(path, out var canonical) && !IsStaticAsset(path))
        {
            context.Response.StatusCode = StatusCodes.Status301MovedPermanently;
            context.Response.Headers.Location = canonical;
            return;
        }

        // www → apex
        var host = request.Host.Host;
        if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
        {
            var apex = host["www.".Length..];
            var target = $"https://{apex}{request.PathBase}{request.Path}{request.QueryString}";
            context.Response.StatusCode = StatusCodes.Status301MovedPermanently;
            context.Response.Headers.Location = target;
            return;
        }

        // When TLS is on (production), push plain HTTP up to HTTPS.
        if (request.Scheme == "http"
            && request.Host.Host is not ("localhost" or "127.0.0.1" or "::1"))
        {
            var target = $"https://{request.Host}{request.PathBase}{request.Path}{request.QueryString}";
            context.Response.StatusCode = StatusCodes.Status301MovedPermanently;
            context.Response.Headers.Location = target;
            return;
        }

        // Assets first — the page catch-all must not swallow them.
        if (IsStaticAsset(path))
        {
            if (await TryServeStaticAsync(context, path))
            {
                return;
            }

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (_router.TryMatch("GET", path, out var handler, out var values))
        {
            var result = await handler!(values);
            if (result is NotFoundResult)
            {
                result = await NotFoundPageAsync(path, context.RequestAborted);
            }

            await WriteAsync(context, result);
            return;
        }

        await WriteAsync(context, await NotFoundPageAsync(path, context.RequestAborted));
    }

    private void MapRoutes()
    {
        _router.Get("/", _ => _home.Index());
        _router.Get("/blog", _ => _writing.Index());
        _router.Get("/blog/{slug}", p => _writing.Show(p["slug"]));
        _router.Get("/{slug}", p => _pages.Show(p["slug"]));
    }

    private async Task WriteAsync(HttpContext context, Result result)
    {
        switch (result)
        {
            case RedirectResult redirect:
                context.Response.StatusCode = redirect.Status;
                context.Response.Headers.Location = redirect.Location;
                return;

            case EmptyResult empty:
                context.Response.StatusCode = empty.Status;
                return;

            case TextResult text:
                context.Response.StatusCode = text.Status;
                context.Response.ContentType = "text/plain; charset=utf-8";
                await context.Response.WriteAsync(text.Body);
                return;

            case HtmlResult html:
                context.Response.StatusCode = html.Status;
                context.Response.ContentType = "text/html; charset=utf-8";
                await context.Response.WriteAsync(html.Body);
                return;
        }
    }

    private async Task<Result> NotFoundPageAsync(string path, CancellationToken ct)
    {
        var html = await _views.RenderPageAsync(
            "errors/not-found.liquid",
            new { path },
            "Not found — saranga.dev",
            "That page isn't here.",
            path,
            ct);

        return Result.Html(html, StatusCodes.Status404NotFound);
    }

    private static bool IsStaticAsset(string path)
    {
        var relative = path.TrimStart('/');
        return relative == "styles.css"
            || relative == "favicon.svg"
            || relative.StartsWith("fonts/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryCanonicalRedirect(string path, out string location)
    {
        location = path;

        if (path is "/index.html")
        {
            location = "/";
            return true;
        }

        if (path.EndsWith("/index.html", StringComparison.OrdinalIgnoreCase))
        {
            location = path[..^("index.html".Length)];
            return true;
        }

        if (path.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            location = path[..^(".html".Length)];
            return true;
        }

        return false;
    }

    private async Task<bool> TryServeStaticAsync(HttpContext context, string path)
    {
        if (!IsStaticAsset(path))
        {
            return false;
        }

        var relative = path.TrimStart('/');
        if (relative == "styles.css")
        {
            await WriteFileAsync(context, _cssBundlePath, "text/css; charset=utf-8");
            return true;
        }

        var fullPath = Path.GetFullPath(Path.Combine(_publicRoot, relative));
        if (!fullPath.StartsWith(Path.GetFullPath(_publicRoot), StringComparison.Ordinal)
            || !File.Exists(fullPath))
        {
            return false;
        }

        await WriteFileAsync(context, fullPath, ContentType(fullPath));
        return true;
    }

    private static async Task WriteFileAsync(HttpContext context, string fullPath, string contentType)
    {
        if (!File.Exists(fullPath))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = contentType;
        context.Response.Headers.CacheControl = "public, max-age=3600";
        await context.Response.SendFileAsync(fullPath);
    }

    private static string ContentType(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".css" => "text/css; charset=utf-8",
            ".svg" => "image/svg+xml",
            ".woff2" => "font/woff2",
            ".woff" => "font/woff",
            ".txt" => "text/plain; charset=utf-8",
            ".js" => "text/javascript; charset=utf-8",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".ico" => "image/x-icon",
            _ => "application/octet-stream",
        };
}
