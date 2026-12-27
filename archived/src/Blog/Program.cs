using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Saranga;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var siteRoot = FindSiteRoot();
        var port = ResolvePort(args);
        var site = new Site(siteRoot);

        // Kestrel + our Site. No MVC, no Razor, no endpoint-routing package.
        var builder = WebApplication.CreateSlimBuilder(args);
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            var certPath = Environment.GetEnvironmentVariable("TLS_CERT");
            var keyPath = Environment.GetEnvironmentVariable("TLS_KEY");

            if (!string.IsNullOrEmpty(certPath) && !string.IsNullOrEmpty(keyPath))
            {
                // Public edge: TLS terminated here, HTTP on 80 redirects to HTTPS.
                kestrel.ListenAnyIP(443, listen => listen.UseHttps(certPath, keyPath));
                kestrel.ListenAnyIP(80);
            }
            else
            {
                kestrel.Listen(IPAddress.Any, port);
            }
        });
        builder.Logging.ClearProviders();
        builder.Logging.AddSimpleConsole(console =>
        {
            console.TimestampFormat = "HH:mm:ss ";
            console.SingleLine = true;
        });

        await using var app = builder.Build();

        app.Run(async context =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            await site.HandleAsync(context);
            sw.Stop();
            app.Logger.LogInformation(
                "{Method} {Path} → {Status} in {Elapsed}ms",
                context.Request.Method,
                context.Request.Path.HasValue ? context.Request.Path.Value : "/",
                context.Response.StatusCode,
                sw.ElapsedMilliseconds);
        });

        app.Logger.LogInformation(
            "saranga.dev listening on http://127.0.0.1:{Port}  (root: {Root})",
            port,
            siteRoot);

        await app.RunAsync();
        return 0;
    }

    private static int ResolvePort(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] is "--port" or "-p" && int.TryParse(args[i + 1], out var port))
            {
                return port;
            }
        }

        return int.TryParse(Environment.GetEnvironmentVariable("PORT"), out var fromEnv)
            ? fromEnv
            : 8080;
    }

    /// <summary>Walk up from cwd/binary until we find templates/layout.liquid.</summary>
    private static string FindSiteRoot()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "templates", "layout.liquid")))
                {
                    return dir.FullName;
                }

                dir = dir.Parent;
            }
        }

        throw new InvalidOperationException(
            "Could not locate site root (looking for templates/layout.liquid). " +
            "Run from the repository, or publish with templates/ next to the binary.");
    }
}
