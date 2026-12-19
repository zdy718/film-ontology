using System.Text;
using System.Text.RegularExpressions;

namespace FilmOS.Integrations.Fountain;

public static class FountainElementType
{
    public const string SceneHeading = "scene_heading";
    public const string Action = "action";
    public const string Character = "character";
    public const string Parenthetical = "parenthetical";
    public const string Dialogue = "dialogue";
    public const string Transition = "transition";
    public const string Centered = "centered";
    public const string Section = "section";
    public const string Synopsis = "synopsis";
    public const string Note = "note";
    public const string PageBreak = "page_break";
    public const string Lyric = "lyric";
    public const string Boneyard = "boneyard";
}

public sealed record FountainElement(
    string Type,
    string Text,
    int Line,
    string? SceneNumber = null,
    int Depth = 0,
    bool Dual = false,
    bool Forced = false);

public enum DiagnosticSeverity { Info, Warning, Error }

public sealed record ParserDiagnostic(int Line, DiagnosticSeverity Severity, string Code, string Message);

public sealed record FountainDocument(
    IReadOnlyList<KeyValuePair<string, string>> TitlePage,
    IReadOnlyList<FountainElement> Elements,
    IReadOnlyList<ParserDiagnostic> Diagnostics);

/// <summary>
/// Parser for the supported Fountain subset (see docs/fountain-support.md).
/// Inline emphasis markup (*, **, _) is preserved verbatim, not interpreted.
/// </summary>
public static partial class FountainParser
{
    public const string Version = "filmos-fountain/0.1.0";
    public const int MaxInputBytes = 5 * 1024 * 1024;

    [GeneratedRegex(@"^(INT|EXT|EST|INT\.?/EXT|EXT\.?/INT|I/E)[\.\s]", RegexOptions.IgnoreCase)]
    private static partial Regex HeadingPrefix();

    [GeneratedRegex(@"\s+#([A-Za-z0-9\.\-]+)#\s*$")]
    private static partial Regex SceneNumberSuffix();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9 _\-]*:")]
    private static partial Regex TitleKey();

    [GeneratedRegex(@"^\s*={3,}\s*$")]
    private static partial Regex PageBreakLine();

    public static FountainDocument Parse(string input)
    {
        var diagnostics = new List<ParserDiagnostic>();
        var text = input.Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('\uFEFF');
        var lines = text.Split('\n');
        var elements = new List<FountainElement>();
        var titlePage = new List<KeyValuePair<string, string>>();

        var i = ParseTitlePage(lines, titlePage);

        var actionBuffer = new StringBuilder();
        var actionLine = 0;
        var actionForced = false;

        void FlushAction()
        {
            if (actionBuffer.Length == 0) return;
            elements.Add(new FountainElement(FountainElementType.Action, actionBuffer.ToString().TrimEnd('\n'), actionLine, Forced: actionForced));
            actionBuffer.Clear();
            actionForced = false;
        }

        bool PrevBlank(int idx) => idx == 0 || string.IsNullOrWhiteSpace(lines[idx - 1]);
        bool NextBlank(int idx) => idx + 1 >= lines.Length || string.IsNullOrWhiteSpace(lines[idx + 1]);

        while (i < lines.Length)
        {
            var raw = lines[i];
            var line = raw.TrimEnd();
            var trimmed = line.Trim();
            var lineNo = i + 1;

            if (trimmed.Length == 0)
            {
                FlushAction();
                i++;
                continue;
            }

            // Boneyard /* ... */ (may span lines).
            if (trimmed.StartsWith("/*"))
            {
                FlushAction();
                var sb = new StringBuilder();
                var start = i;
                var closed = false;
                while (i < lines.Length)
                {
                    sb.AppendLine(lines[i]);
                    if (lines[i].Contains("*/") && (i > start || trimmed.IndexOf("*/", 2, StringComparison.Ordinal) >= 0)) { closed = true; i++; break; }
                    i++;
                }
                if (!closed)
                    diagnostics.Add(new(start + 1, DiagnosticSeverity.Warning, "unclosed_boneyard", "Boneyard '/*' was never closed; the remaining text was treated as boneyard."));
                var body = sb.ToString().Trim();
                body = body.StartsWith("/*") ? body[2..] : body;
                body = body.EndsWith("*/") ? body[..^2] : body;
                elements.Add(new FountainElement(FountainElementType.Boneyard, body.Trim(), start + 1));
                continue;
            }

            // Standalone note [[ ... ]] (may span lines).
            if (trimmed.StartsWith("[[") && PrevBlank(i))
            {
                var sb = new StringBuilder();
                var start = i;
                var closed = false;
                while (i < lines.Length)
                {
                    sb.Append(lines[i].Trim()).Append('\n');
                    if (lines[i].Contains("]]")) { closed = true; i++; break; }
                    i++;
                }
                var body = sb.ToString().Trim();
                if (closed && body.EndsWith("]]"))
                {
                    FlushAction();
                    elements.Add(new FountainElement(FountainElementType.Note, body[2..^2].Trim(), start + 1));
                    continue;
                }
                if (!closed)
                    diagnostics.Add(new(start + 1, DiagnosticSeverity.Warning, "unclosed_note", "Note '[[' was never closed; treated as action."));
                i = start; // fall through: treat as action
            }

            if (PageBreakLine().IsMatch(trimmed))
            {
                FlushAction();
                elements.Add(new FountainElement(FountainElementType.PageBreak, "", lineNo));
                i++;
                continue;
            }

            if (trimmed.StartsWith('#'))
            {
                FlushAction();
                var depth = trimmed.TakeWhile(c => c == '#').Count();
                elements.Add(new FountainElement(FountainElementType.Section, trimmed[depth..].Trim(), lineNo, Depth: depth));
                i++;
                continue;
            }

            if (trimmed.StartsWith('=') )
            {
                FlushAction();
                elements.Add(new FountainElement(FountainElementType.Synopsis, trimmed[1..].Trim(), lineNo));
                i++;
                continue;
            }

            if (trimmed.StartsWith('~'))
            {
                FlushAction();
                elements.Add(new FountainElement(FountainElementType.Lyric, trimmed[1..].Trim(), lineNo));
                i++;
                continue;
            }

            if (trimmed.StartsWith('!'))
            {
                if (actionBuffer.Length == 0) { actionLine = lineNo; actionForced = true; }
                actionBuffer.Append(line.TrimStart()[1..]).Append('\n');
                i++;
                continue;
            }

            // Centered >text<
            if (trimmed.StartsWith('>') && trimmed.EndsWith('<') && trimmed.Length >= 2)
            {
                FlushAction();
                elements.Add(new FountainElement(FountainElementType.Centered, trimmed[1..^1].Trim(), lineNo));
                i++;
                continue;
            }

            // Forced transition
            if (trimmed.StartsWith('>'))
            {
                FlushAction();
                elements.Add(new FountainElement(FountainElementType.Transition, trimmed[1..].Trim(), lineNo, Forced: true));
                i++;
                continue;
            }

            // Scene heading: forced with '.' or a standard prefix, preceded by a blank line.
            var forcedHeading = trimmed.Length > 1 && trimmed[0] == '.' && trimmed[1] != '.';
            if (PrevBlank(i) && (forcedHeading || HeadingPrefix().IsMatch(trimmed)))
            {
                FlushAction();
                var heading = forcedHeading ? trimmed[1..].Trim() : trimmed;
                string? number = null;
                var m = SceneNumberSuffix().Match(heading);
                if (m.Success)
                {
                    number = m.Groups[1].Value;
                    heading = heading[..m.Index].TrimEnd();
                }
                if (!NextBlank(i))
                    diagnostics.Add(new(lineNo, DiagnosticSeverity.Info, "heading_not_followed_by_blank", "Scene heading is not followed by a blank line."));
                elements.Add(new FountainElement(FountainElementType.SceneHeading, heading, lineNo, SceneNumber: number, Forced: forcedHeading));
                i++;
                continue;
            }

            // Transition: uppercase line ending in "TO:" surrounded by blank lines.
            if (PrevBlank(i) && NextBlank(i) && trimmed.EndsWith("TO:") && IsUpper(trimmed))
            {
                FlushAction();
                elements.Add(new FountainElement(FountainElementType.Transition, trimmed, lineNo));
                i++;
                continue;
            }

            // Character cue followed by dialogue.
            var forcedCharacter = trimmed.StartsWith('@');
            if (PrevBlank(i) && !NextBlank(i) && (forcedCharacter || IsCharacterCue(trimmed)))
            {
                FlushAction();
                var cue = forcedCharacter ? trimmed[1..].Trim() : trimmed;
                var dual = cue.EndsWith('^');
                if (dual) cue = cue[..^1].TrimEnd();
                elements.Add(new FountainElement(FountainElementType.Character, cue, lineNo, Dual: dual, Forced: forcedCharacter));
                i++;
                var dialogue = new StringBuilder();
                var dialogueLine = 0;
                while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]))
                {
                    var d = lines[i].Trim();
                    if (d.StartsWith('(') && d.EndsWith(')'))
                    {
                        if (dialogue.Length > 0)
                        {
                            elements.Add(new FountainElement(FountainElementType.Dialogue, dialogue.ToString().TrimEnd('\n'), dialogueLine, Dual: dual));
                            dialogue.Clear();
                        }
                        elements.Add(new FountainElement(FountainElementType.Parenthetical, d, i + 1, Dual: dual));
                    }
                    else
                    {
                        if (dialogue.Length == 0) dialogueLine = i + 1;
                        dialogue.Append(d).Append('\n');
                    }
                    i++;
                }
                if (dialogue.Length > 0)
                    elements.Add(new FountainElement(FountainElementType.Dialogue, dialogue.ToString().TrimEnd('\n'), dialogueLine, Dual: dual));
                continue;
            }

            // Default: action (preserve internal line breaks).
            if (actionBuffer.Length == 0) actionLine = lineNo;
            actionBuffer.Append(line).Append('\n');
            i++;
        }
        FlushAction();

        if (!elements.Any(e => e.Type == FountainElementType.SceneHeading))
            diagnostics.Add(new(1, DiagnosticSeverity.Warning, "no_scene_headings", "No scene headings were found; the script has no scenes to reconcile."));

        return new FountainDocument(titlePage, elements, diagnostics);
    }

    private static int ParseTitlePage(string[] lines, List<KeyValuePair<string, string>> titlePage)
    {
        var i = 0;
        while (i < lines.Length && string.IsNullOrWhiteSpace(lines[i])) i++;
        if (i >= lines.Length || !TitleKey().IsMatch(lines[i]) || HeadingPrefix().IsMatch(lines[i].Trim()))
            return 0;
        // A title page needs a "Key:" first line followed eventually by a blank line.
        string? key = null;
        var value = new StringBuilder();
        void Commit()
        {
            if (key is not null) titlePage.Add(new(key, value.ToString().Trim()));
            value.Clear();
        }
        for (; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line)) { Commit(); return i + 1; }
            if (key is not null && (line.StartsWith("   ") || line.StartsWith('\t')))
            {
                value.Append(line.Trim()).Append('\n');
                continue;
            }
            var colon = line.IndexOf(':');
            if (colon <= 0) { Commit(); return i; }
            Commit();
            key = line[..colon].Trim();
            var rest = line[(colon + 1)..].Trim();
            if (rest.Length > 0) value.Append(rest).Append('\n');
        }
        Commit();
        return i;
    }

    private static bool IsUpper(string s) => s.Any(char.IsLetter) && s == s.ToUpperInvariant();

    private static bool IsCharacterCue(string s)
    {
        var name = s.EndsWith('^') ? s[..^1] : s;
        var paren = name.IndexOf('(');
        if (paren >= 0) name = name[..paren];
        name = name.Trim();
        return name.Length > 0 && name.Any(char.IsLetter) && name == name.ToUpperInvariant() && !name.EndsWith(':');
    }
}
