using Saranga.Content;
using Saranga.Http;
using Saranga.Templating;

namespace Saranga.Web;

public sealed class PagesController(ViewRenderer views, ContentLibrary content) : Controller(views)
{
    public async Task<Result> Show(string slug, CancellationToken ct = default)
    {
        var page = content.Page(slug);
        if (page is null)
        {
            return NotFound();
        }

        return await FragmentAsync(page.BodyHtml, page.Title, page.Description, $"/{slug}", ct);
    }
}
