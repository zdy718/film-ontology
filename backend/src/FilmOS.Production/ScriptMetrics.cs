using FilmOS.Narrative;

namespace FilmOS.Production;

/// <summary>
/// Page-length estimate in eighths of a page, the unit stripboards use. A deterministic approximation of standard
/// screenplay pagination (about 55 lines per page, 57 characters per action line, 35 per dialogue line). It is not a
/// substitute for paginated PDF output.
/// </summary>
public static class ScriptMetrics
{
    private const double LinesPerPage = 55.0;

    public static int Lines(IEnumerable<ScriptBlock> blocks)
    {
        var lines = 2; // heading plus the blank line after it
        foreach (var b in blocks)
        {
            var len = Math.Max(1, b.Text.Length);
            lines += b.Type switch
            {
                "action" => (int)Math.Ceiling(len / 57.0) + 1,
                "character" => 1,
                "dialogue" => (int)Math.Ceiling(len / 35.0) + 1,
                "parenthetical" => (int)Math.Ceiling(len / 25.0),
                "transition" => 2,
                "centered" => 2,
                "section" or "synopsis" or "note" or "boneyard" => 0,
                "page_break" => 0,
                _ => (int)Math.Ceiling(len / 57.0) + 1,
            };
        }
        return lines;
    }

    public static int PageEighths(IEnumerable<ScriptBlock> blocks) =>
        Math.Max(1, (int)Math.Round(Lines(blocks) / LinesPerPage * 8, MidpointRounding.AwayFromZero));

    /// <summary>"1 3/8" style label.</summary>
    public static string FormatEighths(int eighths)
    {
        var whole = eighths / 8;
        var rest = eighths % 8;
        return (whole, rest) switch
        {
            (0, _) => $"{rest}/8",
            (_, 0) => $"{whole}",
            _ => $"{whole} {rest}/8",
        };
    }

    /// <summary>Rough screen time at the "one page ≈ one minute" convention.</summary>
    public static int EstimatedSeconds(int eighths) => (int)Math.Round(eighths * 60 / 8.0);
}
