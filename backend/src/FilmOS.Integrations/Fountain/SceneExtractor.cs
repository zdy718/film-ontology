using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace FilmOS.Integrations.Fountain;

public sealed record ParsedHeading(string? Setting, string? Location, string? TimeOfDay);

public sealed record ExtractedScene(
    int Ordinal,
    string Heading,
    ParsedHeading Parsed,
    string? SceneNumber,
    IReadOnlyList<FountainElement> Elements,
    string Fingerprint,
    IReadOnlyList<string> Characters,
    Guid? MarkerId,
    Guid? RepeatOfId,
    string? Synopsis,
    IReadOnlyList<string> SectionPath,
    int Line);

public sealed record ExtractedScript(
    IReadOnlyList<KeyValuePair<string, string>> TitlePage,
    IReadOnlyList<FountainElement> Prelude,
    IReadOnlyList<ExtractedScene> Scenes,
    IReadOnlyList<ParserDiagnostic> Diagnostics);

/// <summary>Groups parsed elements into scenes, parses headings and computes content fingerprints.</summary>
public static partial class SceneExtractor
{
    [GeneratedRegex(@"^(?<set>INT\.?\s*/\s*EXT\.?|EXT\.?\s*/\s*INT\.?|I/E\.?|INT\.?|EXT\.?|EST\.?)\s+(?<rest>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex HeadingParts();

    [GeneratedRegex(@"\s+[-–—]+\s+")]
    private static partial Regex TimeSeparator();

    [GeneratedRegex(@"filmos:(?:scene|repeat)=(?<id>[0-9a-fA-F\-]{36})")]
    private static partial Regex Marker();

    [GeneratedRegex(@"filmos:scene=(?<id>[0-9a-fA-F\-]{36})")]
    private static partial Regex SceneMarker();

    [GeneratedRegex(@"filmos:repeat=(?<id>[0-9a-fA-F\-]{36})")]
    private static partial Regex RepeatMarker();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    public static ExtractedScript Extract(FountainDocument doc)
    {
        var prelude = new List<FountainElement>();
        var scenes = new List<ExtractedScene>();
        var sections = new List<(int Depth, string Title)>();
        FountainElement? heading = null;
        var current = new List<FountainElement>();

        void Close()
        {
            if (heading is null) return;
            scenes.Add(Build(scenes.Count + 1, heading, current, sections.Select(s => s.Title).ToList()));
            current = [];
        }

        foreach (var el in doc.Elements)
        {
            if (el.Type == FountainElementType.Section)
            {
                while (sections.Count > 0 && sections[^1].Depth >= el.Depth) sections.RemoveAt(sections.Count - 1);
                sections.Add((el.Depth, el.Text));
            }
            if (el.Type == FountainElementType.SceneHeading)
            {
                Close();
                heading = el;
                continue;
            }
            if (heading is null) prelude.Add(el);
            else current.Add(el);
        }
        Close();
        return new ExtractedScript(doc.TitlePage, prelude, scenes, doc.Diagnostics);
    }

    public static ParsedHeading ParseHeading(string heading)
    {
        var m = HeadingParts().Match(heading.Trim());
        string? setting = null;
        var rest = heading.Trim();
        if (m.Success)
        {
            setting = Regex.Replace(m.Groups["set"].Value.ToUpperInvariant(), @"[\s\.]", "");
            rest = m.Groups["rest"].Value.Trim();
        }
        var parts = TimeSeparator().Split(rest);
        if (parts.Length >= 2)
            return new ParsedHeading(setting, string.Join(" - ", parts[..^1]).Trim(), parts[^1].Trim());
        return new ParsedHeading(setting, rest.Length > 0 ? rest : null, null);
    }

    public static string NormalizeHeading(string heading) =>
        Whitespace().Replace(heading.Trim().ToUpperInvariant().Replace('–', '-').Replace('—', '-'), " ");

    public static string CharacterName(string cue)
    {
        var name = cue;
        var paren = name.IndexOf('(');
        if (paren >= 0) name = name[..paren];
        return Whitespace().Replace(name.Trim().ToUpperInvariant(), " ");
    }

    /// <summary>Content identity independent of scene numbers, ID markers and whitespace.</summary>
    public static string Fingerprint(string heading, IEnumerable<(string Type, string Text)> blocks)
    {
        var sb = new StringBuilder();
        sb.Append(NormalizeHeading(heading)).Append('\n');
        foreach (var (type, text) in blocks)
        {
            if (type == FountainElementType.Note && Marker().IsMatch(text)) continue;
            if (type is FountainElementType.Boneyard) continue;
            var t = Marker().Replace(text, "");
            t = t.Replace("[[]]", "");
            t = Whitespace().Replace(t.Trim(), " ");
            if (t.Length == 0) continue;
            sb.Append(type).Append('|').Append(t).Append('\n');
        }
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    public static Guid? FindMarker(IEnumerable<string> texts) => Find(SceneMarker(), texts);

    public static Guid? FindRepeatMarker(IEnumerable<string> texts) => Find(RepeatMarker(), texts);

    private static Guid? Find(Regex regex, IEnumerable<string> texts)
    {
        foreach (var t in texts)
        {
            var m = regex.Match(t);
            if (m.Success && Guid.TryParse(m.Groups["id"].Value, out var id)) return id;
        }
        return null;
    }

    public static string MarkerNote(Guid sceneId) => $"filmos:scene={sceneId}";

    public static string RepeatNote(Guid sceneId) => $"filmos:repeat={sceneId}";

    private static ExtractedScene Build(int ordinal, FountainElement heading, List<FountainElement> elements, List<string> sections)
    {
        var characters = elements.Where(e => e.Type == FountainElementType.Character)
            .Select(e => CharacterName(e.Text)).Distinct().ToList();
        var markerTexts = elements.Where(e => e.Type is FountainElementType.Note or FountainElementType.Action or FountainElementType.Synopsis).Select(e => e.Text).ToList();
        var marker = FindMarker(markerTexts);
        var repeat = marker is null ? FindRepeatMarker(markerTexts) : null;
        var synopsis = elements.FirstOrDefault(e => e.Type == FountainElementType.Synopsis)?.Text;
        // Exclude pure marker notes from stored content.
        var content = elements.Where(e => !(e.Type == FountainElementType.Note && Marker().IsMatch(e.Text) && Marker().Replace(e.Text, "").Trim().Length == 0)).ToList();
        var fp = Fingerprint(heading.Text, content.Select(e => (e.Type, e.Text)));
        return new ExtractedScene(ordinal, heading.Text, ParseHeading(heading.Text), heading.SceneNumber, content, fp,
            characters, marker, repeat, synopsis, sections, heading.Line);
    }
}
