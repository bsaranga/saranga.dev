namespace Saranga.Rendering;

/// <summary>
/// The seam between the app and whichever templating library is in use.
/// Everything above this interface is engine-agnostic; swapping engines means
/// writing one new implementation and changing one DI registration.
/// </summary>
public interface ITemplateEngine
{
    /// <param name="name">Template name relative to the Views folder, without extension, e.g. "blog/post".</param>
    /// <param name="globals">Top-level variables the template can read, e.g. "model", "title", "content".</param>
    ValueTask RenderAsync(string name, IReadOnlyDictionary<string, object?> globals, TextWriter output);

    /// <summary>Like <see cref="RenderAsync"/>, but for a template held in a string rather than a file.</summary>
    ValueTask RenderSourceAsync(string source, IReadOnlyDictionary<string, object?> globals, TextWriter output);
}
