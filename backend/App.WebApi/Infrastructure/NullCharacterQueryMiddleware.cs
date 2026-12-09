using App.Contracts.Responses;

namespace App.WebApi.Infrastructure;

/// <summary>
/// Answers 400 when the path or a query string value contains a NUL character (%00).
/// PostgreSQL rejects NUL in text parameters, so such a search would otherwise end in a 500,
/// on endpoints that anyone can call without signing in.
/// </summary>
public sealed class NullCharacterQueryMiddleware(RequestDelegate next)
{
    private static readonly ErrorDetails InvalidCharacters =
        new("Request.InvalidCharacters", "The request contains characters that are not allowed.");

    public async Task InvokeAsync(HttpContext context)
    {
        if (ContainsNullCharacter(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(InvalidCharacters);
            return;
        }

        await next(context);
    }

    private static bool ContainsNullCharacter(HttpRequest request) =>
        (request.Path.Value?.Contains('\0') ?? false)
        || request.Query.Any(pair =>
            pair.Key.Contains('\0') || pair.Value.Any(value => value?.Contains('\0') ?? false));
}
