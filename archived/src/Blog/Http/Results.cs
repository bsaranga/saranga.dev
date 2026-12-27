using Microsoft.AspNetCore.Http;

namespace Saranga.Http;

/// <summary>What a handler hands back to the server. The kernel writes it.</summary>
public abstract record Result
{
    public static Result Html(string body, int status = StatusCodes.Status200OK) =>
        new HtmlResult(body, status);

    public static Result Text(string body, int status = StatusCodes.Status200OK) =>
        new TextResult(body, status);

    public static Result Redirect(string location, bool permanent = true) =>
        new RedirectResult(location, permanent);

    public static Result NotFound(string? body = null) =>
        body is null
            ? new NotFoundResult()
            : new HtmlResult(body, StatusCodes.Status404NotFound);

    public static Result StatusCode(int status) =>
        new EmptyResult(status);
}

/// <summary>Marker the site expands into the pretty 404 page.</summary>
public sealed record NotFoundResult : Result;

public sealed record HtmlResult(string Body, int Status) : Result;

public sealed record TextResult(string Body, int Status) : Result;

public sealed record RedirectResult(string Location, bool Permanent) : Result
{
    public int Status => Permanent
        ? StatusCodes.Status301MovedPermanently
        : StatusCodes.Status302Found;
}

public sealed record EmptyResult(int Status) : Result;
