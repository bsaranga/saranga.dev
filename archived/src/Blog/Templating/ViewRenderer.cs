using System.Collections.Concurrent;
using System.Text.Encodings.Web;
using Fluid;
using Microsoft.Extensions.FileProviders;

namespace Saranga.Templating;

/// <summary>
/// Fluid (Liquid) renderer. One shared parser, one shared options instance,
/// a parsed-template cache. A fresh <see cref="TemplateContext"/> per render.
/// </summary>
public sealed class ViewRenderer
{
    private static readonly FluidParser Parser = new();

    private readonly string _templatesRoot;
    private readonly TemplateOptions _options;
    private readonly ConcurrentDictionary<string, IFluidTemplate> _cache = new(StringComparer.Ordinal);

    public ViewRenderer(string templatesRoot)
    {
        _templatesRoot = templatesRoot;
        _options = new TemplateOptionsBuilder()
            .WithFileProvider(new FileProviderTemplateFileProvider(new PhysicalFileProvider(templatesRoot)))
            .WithDefaultFileExtension(".liquid")
            .WithModelNamesComparer(StringComparers.CamelCase)
            .WithCultureInfo(System.Globalization.CultureInfo.InvariantCulture)
            .WithTimeZone(TimeZoneInfo.Utc)
            .Build();
    }

    public async Task<string> RenderAsync(
        string templatePath,
        object? model = null,
        CancellationToken cancellationToken = default)
    {
        var template = GetTemplate(templatePath);
        var context = new TemplateContext(model ?? new { }, _options)
        {
            CancellationToken = cancellationToken,
        };

        return await template.RenderAsync(context, HtmlEncoder.Default);
    }

    /// <summary>Layout wrap: render a body template, then inject it into the layout as raw HTML.</summary>
    public async Task<string> RenderPageAsync(
        string bodyTemplate,
        object? bodyModel,
        string title,
        string description,
        string path,
        CancellationToken cancellationToken = default)
    {
        var body = await RenderAsync(bodyTemplate, bodyModel, cancellationToken);

        return await RenderAsync("layout.liquid", new
        {
            title,
            description,
            content = body,
            path,
        }, cancellationToken);
    }

    private IFluidTemplate GetTemplate(string templatePath)
    {
        return _cache.GetOrAdd(templatePath, static (path, self) =>
        {
            var fullPath = Path.Combine(self._templatesRoot, path);
            var source = File.ReadAllText(fullPath);

            if (!Parser.TryParse(source, out var template, out var error))
            {
                throw new InvalidOperationException($"Failed to parse '{path}': {error}");
            }

            return template;
        }, this);
    }
}
