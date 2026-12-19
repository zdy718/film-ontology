namespace FilmOS.Ontology.Kernel;

/// <summary>Base for domain failures that map onto HTTP problem details (spec §24).</summary>
public abstract class DomainException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
    public IDictionary<string, object?> Details { get; } = new Dictionary<string, object?>();

}

public static class DomainExceptionExtensions
{
    public static T With<T>(this T ex, string key, object? value) where T : DomainException
    {
        ex.Details[key] = value;
        return ex;
    }
}

/// <summary>404 — also used for unauthorized access to avoid disclosing existence.</summary>
public sealed class NotFoundException(string what, object? id = null)
    : DomainException("not_found", id is null ? $"{what} not found." : $"{what} '{id}' not found.");

/// <summary>403 — the caller can see the project but lacks the role for this action.</summary>
public sealed class ForbiddenException(string message = "You do not have permission to perform this action.")
    : DomainException("forbidden", message);

/// <summary>409 — expected version mismatch or state conflict.</summary>
public sealed class ConflictException(string code, string message) : DomainException(code, message)
{
    public static ConflictException Version(string what, long expected, long actual) =>
        new ConflictException("version_conflict",
                $"{what} was modified by someone else (expected version {expected}, current {actual}).")
            .With("expectedVersion", expected).With("currentVersion", actual);
}

/// <summary>422 — well-formed input that violates a domain rule.</summary>
public sealed class DomainValidationException(string code, string message) : DomainException(code, message);

public static class Guard
{
    public static string Required(string? value, string field, int max = 500)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainValidationException("required", $"'{field}' is required.");
        var trimmed = value.Trim();
        if (trimmed.Length > max)
            throw new DomainValidationException("too_long", $"'{field}' must be at most {max} characters.");
        return trimmed;
    }

    public static string? Optional(string? value, string field, int max = 20_000)
    {
        if (value is null) return null;
        if (value.Length > max)
            throw new DomainValidationException("too_long", $"'{field}' must be at most {max} characters.");
        return value;
    }

    public static void ExpectVersion(string what, long? expected, long actual)
    {
        if (expected is { } e && e != actual) throw ConflictException.Version(what, e, actual);
    }
}
