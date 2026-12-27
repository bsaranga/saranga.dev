using Saranga.Content;
using Saranga.Http;
using Saranga.Templating;

namespace Saranga.Web;

public sealed class HomeController(ViewRenderer views, ContentLibrary content) : Controller(views)
{
    public async Task<Result> Index(CancellationToken ct = default)
    {
        var html = await Views.RenderPageAsync(
            "pages/home.liquid",
            new
            {
                posts = content.Posts,
                curated = Curated.All,
            },
            "saranga.dev",
            "Notes on shipping software that lasts. Opinionated where it matters.",
            "/",
            ct);

        return Result.Html(html);
    }
}
