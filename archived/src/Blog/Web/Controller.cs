using Saranga.Http;
using Saranga.Templating;

namespace Saranga.Web;

/// <summary>
/// A controller is a plain class. Actions return a <see cref="Result"/>.
/// No base-class magic, no attribute routing — the <see cref="Site"/> maps paths to methods.
/// </summary>
public abstract class Controller(ViewRenderer views)
{
    protected ViewRenderer Views { get; } = views;

    protected Task<Result> PageAsync(
        string template,
        object? model,
        string title,
        string description,
        string path,
        CancellationToken cancellationToken = default) =>
        RenderAsync(template, model, title, description, path, cancellationToken);

    /// <summary>Render body HTML straight into the layout (no body template).</summary>
    protected async Task<Result> FragmentAsync(
        string bodyHtml,
        string title,
        string description,
        string path,
        CancellationToken cancellationToken = default)
    {
        var html = await Views.RenderPageAsync(
            "pages/fragment.liquid",
            new { content = bodyHtml },
            title,
            description,
            path,
            cancellationToken);

        return Result.Html(html);
    }

    protected static Result RedirectTo(string location) => Result.Redirect(location);

    protected static Result NotFound() => Result.NotFound();

    private async Task<Result> RenderAsync(
        string template,
        object? model,
        string title,
        string description,
        string path,
        CancellationToken cancellationToken)
    {
        var html = await Views.RenderPageAsync(template, model, title, description, path, cancellationToken);
        return Result.Html(html);
    }
}
