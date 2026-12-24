using System.Text.RegularExpressions;

namespace NERP.Api.Middleware;

public sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";

    [GeneratedRegex("^[A-Za-z0-9._-]{1,128}$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeCorrelationIdRegex();

    public static string SanitizeCorrelationId(string? incoming)
    {
        var candidate = incoming?.Trim();
        return !string.IsNullOrEmpty(candidate) && SafeCorrelationIdRegex().IsMatch(candidate)
            ? candidate
            : Guid.NewGuid().ToString("N");
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var rawIncoming = context.Request.Headers.TryGetValue(HeaderName, out var incoming)
            ? incoming.ToString()
            : null;
        var correlationId = SanitizeCorrelationId(rawIncoming);

        context.TraceIdentifier = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await next(context);
        }
    }
}
