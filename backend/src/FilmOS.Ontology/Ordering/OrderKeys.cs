namespace FilmOS.Ontology.Ordering;

/// <summary>
/// Base-62 fractional order keys (ADR-0003). Keys compare with ordinal string comparison,
/// never end in the zero digit, and a key can always be generated between any two distinct keys.
/// </summary>
public static class OrderKeys
{
    public const string Digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
    private const char Zero = '0';

    public static int Compare(string a, string b) => string.CompareOrdinal(a, b);

    /// <summary>Returns a key strictly between <paramref name="before"/> and <paramref name="after"/>.
    /// Null <paramref name="before"/> means "start", null <paramref name="after"/> means "end".</summary>
    public static string Between(string? before, string? after)
    {
        var a = before ?? "";
        if (a.Length > 0) Validate(a);
        if (after is not null)
        {
            Validate(after);
            if (string.CompareOrdinal(a, after) >= 0)
                throw new ArgumentException($"Order key '{a}' must sort before '{after}'.");
        }
        return Midpoint(a, after);
    }

    /// <summary>Generates <paramref name="count"/> evenly spaced keys (used for bulk creation and rebalancing).</summary>
    public static IReadOnlyList<string> EvenlySpaced(int count)
    {
        if (count <= 0) return [];
        var width = 1;
        var capacity = 62L;
        while (capacity < (count + 1) * 4L) { width++; capacity *= 62; }
        var keys = new List<string>(count);
        for (var i = 1; i <= count; i++)
        {
            var value = (long)((decimal)capacity * i / (count + 1));
            keys.Add(Encode(value, width).TrimEnd(Zero));
        }
        return keys;
    }

    public static bool IsValid(string key) =>
        key.Length > 0 && key[^1] != Zero && key.All(c => Digits.Contains(c));

    private static void Validate(string key)
    {
        if (!IsValid(key)) throw new ArgumentException($"Invalid order key '{key}'.");
    }

    private static string Encode(long value, int width)
    {
        var chars = new char[width];
        for (var i = width - 1; i >= 0; i--)
        {
            chars[i] = Digits[(int)(value % 62)];
            value /= 62;
        }
        return new string(chars);
    }

    private static string Midpoint(string a, string? b)
    {
        if (b is not null)
        {
            // Shared prefix: keep it and recurse on the remainder.
            var n = 0;
            while (n < b.Length && (n < a.Length ? a[n] : Zero) == b[n]) n++;
            if (n > 0)
                return b[..n] + Midpoint(n < a.Length ? a[n..] : "", b[n..]);
        }

        var digitA = a.Length > 0 ? Digits.IndexOf(a[0]) : 0;
        var digitB = b is not null ? Digits.IndexOf(b[0]) : Digits.Length;
        if (digitB - digitA > 1)
            return Digits[(int)Math.Round(0.5 * (digitA + digitB), MidpointRounding.AwayFromZero)].ToString();

        // Adjacent digits.
        if (b is not null && b.Length > 1) return b[..1];
        return Digits[digitA] + Midpoint(a.Length > 0 ? a[1..] : "", null);
    }
}
