using System.Text.Json;
using FilmOS.Application.Common;
using FilmOS.Ontology.Kernel;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FilmOS.Api;

/// <summary>Development authentication (ADR-0005) plus correlation IDs (spec §28 observability).</summary>
public sealed class RequestContextMiddleware(RequestDelegate next)
{
    public const string UserHeader = "X-FilmOS-User";
    public const string CorrelationHeader = "X-Correlation-Id";

    public async Task InvokeAsync(HttpContext http, RequestContext ctx)
    {
        if (http.Request.Headers.TryGetValue(CorrelationHeader, out var corr) && corr.ToString() is { Length: > 0 and <= 64 } c &&
            c.All(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_'))
            ctx.CorrelationId = c;
        http.Response.Headers[CorrelationHeader] = ctx.CorrelationId;

        if (http.Request.Headers.TryGetValue(UserHeader, out var user) && Guid.TryParse(user, out var userId))
            ctx.UserId = userId;

        await next(http);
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
        pd.Extensions["correlationId"] = http.Response.Headers[RequestContextMiddleware.CorrelationHeader].ToString();
        if (extensions is not null)
            foreach (var (k, v) in extensions) pd.Extensions[k] = v;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = pd, Exception = exception });
    }
}
