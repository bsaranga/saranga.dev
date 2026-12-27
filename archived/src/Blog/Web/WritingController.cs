using Saranga.Content;
using Saranga.Http;
using Saranga.Templating;

namespace Saranga.Web;

public sealed class WritingController(ViewRenderer views, ContentLibrary content) : Controller(views)
{
    public async Task<Result> Index(CancellationToken ct = default)
    {
        var html = await Views.RenderPageAsync(
            "writing/index.liquid",
            new
            {
                posts = content.Posts,
                curated = Curated.All,
            },
            "Writing — saranga.dev",
            "Essays on software, product, and craft.",
            "/blog",
            ct);

        return Result.Html(html);
    }

    public async Task<Result> Show(string slug, CancellationToken ct = default)
    {
        var post = content.Post(slug);
        if (post is null)
        {
            return NotFound();
        }

        var html = await Views.RenderPageAsync(
            "writing/post.liquid",
            new
            {
                post = new
                {
                    post.Title,
                    post.Lede,
                    post.Date,
                    post.Minutes,
                    post.BodyHtml,
                },
            },
            $"{post.Title} — saranga.dev",
            post.Description,
            post.Url,
            ct);

        return Result.Html(html);
    }
}
