namespace Saranga.Http;

/// <summary>
/// Tiny path router. Patterns use <c>{name}</c> segments.
/// <code>
///   router.Get("/", _ => home.Index());
///   router.Get("/blog/{slug}", p => writing.Show(p["slug"]));
/// </code>
/// </summary>
public sealed class Router
{
    private readonly List<Route> _routes = [];

    public void Get(string pattern, Func<IReadOnlyDictionary<string, string>, Task<Result>> handler) =>
        Map("GET", pattern, handler);

    public void Map(string method, string pattern, Func<IReadOnlyDictionary<string, string>, Task<Result>> handler) =>
        _routes.Add(new Route(method, Compile(pattern), handler, pattern));

    public bool TryMatch(
        string method,
        string path,
        out Func<IReadOnlyDictionary<string, string>, Task<Result>>? handler,
        out IReadOnlyDictionary<string, string> routeValues)
    {
        foreach (var route in _routes)
        {
            if (!route.Method.Equals(method, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (route.Match(path, out var values))
            {
                handler = route.Handler;
                routeValues = values;
                return true;
            }
        }

        handler = null;
        routeValues = Empty;
        return false;
    }

    private static readonly IReadOnlyDictionary<string, string> Empty =
        new Dictionary<string, string>();

    private static CompiledSegment[] Compile(string pattern)
    {
        var trimmed = pattern.Trim('/');
        if (trimmed.Length == 0)
        {
            return [];
        }

        return trimmed
            .Split('/')
            .Select(segment =>
                segment.StartsWith('{') && segment.EndsWith('}')
                    ? CompiledSegment.Parameter(segment[1..^1])
                    : CompiledSegment.Literal(segment))
            .ToArray();
    }

    private sealed record CompiledSegment(bool IsParameter, string Value)
    {
        public static CompiledSegment Literal(string value) => new(false, value);
        public static CompiledSegment Parameter(string value) => new(true, value);
    }

    private sealed record Route(
        string Method,
        CompiledSegment[] Segments,
        Func<IReadOnlyDictionary<string, string>, Task<Result>> Handler,
        string Pattern)
    {
        public bool Match(string path, out IReadOnlyDictionary<string, string> values)
        {
            values = Empty;
            var parts = path.Trim('/').Length == 0
                ? []
                : path.Trim('/').Split('/');

            if (parts.Length != Segments.Length)
            {
                return false;
            }

            Dictionary<string, string>? captured = null;

            for (var i = 0; i < Segments.Length; i++)
            {
                var segment = Segments[i];
                var part = parts[i];

                if (segment.IsParameter)
                {
                    captured ??= new Dictionary<string, string>(StringComparer.Ordinal);
                    captured[segment.Value] = Uri.UnescapeDataString(part);
                }
                else if (!string.Equals(segment.Value, part, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            values = captured ?? Empty;
            return true;
        }
    }
}
