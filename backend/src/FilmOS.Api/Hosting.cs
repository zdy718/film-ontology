using System.Security.Claims;
using System.Text.Json;
using FilmOS.Application.Common;
using FilmOS.Ontology.Kernel;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FilmOS.Api;

/// <summary>
/// Request identity, correlation IDs (spec §28) and security headers (spec §25).
/// Development header authentication (ADR-0005) is strictly restricted to the Development environment;
/// in non-development environments identity must come from an authenticated principal (OIDC/JWT/cookie).
/// </summary>
public sealed class RequestContextMiddleware(RequestDelegate next, IHostEnvironment env)
{
    public const string UserHeader = "X-FilmOS-User";
    public const string CorrelationHeader = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext http, RequestContext ctx)
    {
        if (http.Request.Headers.TryGetValue(CorrelationHeader, out var corr) && corr.ToString() is { Length: > 0 and <= 64 } c &&
            c.All(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_'))
            ctx.CorrelationId = c;
        // Register via OnStarting so headers survive ASP.NET Core ExceptionHandler response clears.
        http.Response.OnStarting(() =>
        {
            http.Response.Headers[CorrelationHeader] = ctx.CorrelationId;
            http.Response.Headers["X-Content-Type-Options"] = "nosniff";
            http.Response.Headers["Referrer-Policy"] = "no-referrer";
            http.Response.Headers["X-Frame-Options"] = "DENY";
            return Task.CompletedTask;
        });

        if (http.User.Identity?.IsAuthenticated == true)
        {
            var claim = http.User.FindFirstValue("filmos_user_id")
                        ?? http.User.FindFirstValue(ClaimTypes.NameIdentifier)
                        ?? http.User.FindFirstValue("sub");
            if (Guid.TryParse(claim, out var authUserId))
                ctx.UserId = authUserId;
        }
        else if (env.IsDevelopment() && http.Request.Headers.TryGetValue(UserHeader, out var user) && Guid.TryParse(user, out var userId))
        {
            ctx.UserId = userId;
        }

        await next(http);
    }

    /// <summary>Parses a weak or strong numeric ETag from an If-Match header (spec §24 optimistic concurrency).</summary>
    public static long? ParseIfMatch(HttpRequest request)
    {
        if (!request.Headers.TryGetValue("If-Match", out var raw)) return null;
        var s = raw.ToString().Trim();
        if (s.StartsWith("W/", StringComparison.OrdinalIgnoreCase)) s = s[2..].Trim();
        s = s.Trim('"');
        return long.TryParse(s, out var v) ? v : null;
    }
}

/// <summary>Maps failures onto structured problem details (spec §24): 400 / 401 / 403 / 404 / 409 / 422.</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problems, ILogger<DomainExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, code, title, detail, extensions) = exception switch
        {
            UnauthenticatedException e => (401, e.Code, "Unauthenticated", e.Message, e.Details),
            NotFoundException e => (404, e.Code, "Not found", e.Message, e.Details),
            ForbiddenException e => (403, e.Code, "Forbidden", e.Message, e.Details),
            ConflictException e => (409, e.Code, "Conflict", e.Message, e.Details),
            DomainValidationException e => (422, e.Code, "Validation failed", e.Message, e.Details),
            DbUpdateConcurrencyException => (409, "version_conflict", "Conflict", "The record was modified concurrently. Reload and retry.", null),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg } =>
                (409, "unique_violation", "Conflict", $"A conflicting record already exists ({pg.ConstraintName}).", null),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } pg } =>
                (422, "reference_violation", "Validation failed", $"A referenced object does not exist in this project ({pg.ConstraintName}).", null),
            DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.CheckViolation } pg } =>
                (422, "constraint_violation", "Validation failed", $"A domain constraint was violated ({pg.ConstraintName}).", null),
            BadHttpRequestException e => (400, "bad_request", "Bad request", e.Message, null),
            JsonException e => (400, "malformed_json", "Bad request", e.Message, null),
            _ => (500, "internal_error", "Internal error", "An unexpected error occurred.", (IDictionary<string, object?>?)null),
        };
        if (status == 500) logger.LogError(exception, "Unhandled exception");
        else logger.LogInformation("Request failed with {Status} {Code}: {Message}", status, code, exception.Message);

        http.Response.StatusCode = status;
        var pd = new ProblemDetails { Status = status, Title = title, Detail = detail, Type = $"https://filmos.dev/problems/{code}" };
        pd.Extensions["code"] = code;
        var reqCtx = http.RequestServices.GetService<RequestContext>();
        pd.Extensions["correlationId"] = reqCtx?.CorrelationId ?? http.Response.Headers[RequestContextMiddleware.CorrelationHeader].ToString();
        if (extensions is not null)
            foreach (var (k, v) in extensions) pd.Extensions[k] = v;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = pd, Exception = exception });
    }
}
