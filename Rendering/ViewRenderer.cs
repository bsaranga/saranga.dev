namespace Saranga.Rendering;

/// <summary>
/// Renders a view and, optionally, wraps it in a layout. The layout step is done
/// here rather than with engine-specific layout tags so it works with any engine:
/// the view is rendered to a string, then handed to the layout as "content".
/// </summary>
public sealed class ViewRenderer(ITemplateEngine engine)
{
    public async Task<string> RenderAsync(
        string view,
        object? model,
        string? layout = null,
        IReadOnlyDictionary<string, object?>? extras = null)
    {
        var globals = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (extras is not null)
        {
            foreach (var (key, value) in extras) globals[key] = value;
        }
        globals["model"] = model;

        using var body = new StringWriter();
        await engine.RenderAsync(view, globals, body);
        if (layout is null) return body.ToString();

        // Already-rendered HTML: the layout must output it unescaped.
        globals["content"] = body.ToString();

        using var page = new StringWriter();
        await engine.RenderAsync(layout, globals, page);
        return page.ToString();
    }

    /// <summary>
    /// Evaluates a template held in a string — content authored as Liquid — and
    /// returns the HTML. The caller wraps it in a view or the layout.
    /// </summary>
    public async Task<string> RenderSourceAsync(string source, object? model)
    {
        var globals = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["model"] = model,
        };

        using var body = new StringWriter();
        await engine.RenderSourceAsync(source, globals, body);
        return body.ToString();
    }
}
