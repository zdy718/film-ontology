using System.Text;
using System.Text.RegularExpressions;

namespace FilmOS.Integrations.Fountain;

public sealed record ExportBlock(string Type, string Text, bool Dual = false);

public sealed record ExportScene(Guid? Id, string Heading, string? SceneNumber, IReadOnlyList<ExportBlock> Blocks);

public sealed record ExportOptions(bool IncludeIdMarkers = true, bool IncludeSceneNumbers = false, string? DraftStatus = null);

/// <summary>Serialises canonical scenes into Fountain, forcing elements where the plain syntax would be misread.</summary>
public static partial class FountainWriter
{
    [GeneratedRegex(@"^(INT|EXT|EST|INT\.?/EXT|EXT\.?/INT|I/E)[\.\s]", RegexOptions.IgnoreCase)]
    private static partial Regex HeadingPrefix();

    public static string Write(IReadOnlyList<KeyValuePair<string, string>> titlePage, IReadOnlyList<ExportScene> scenes, ExportOptions options)
    {
        var sb = new StringBuilder();
        var tp = titlePage.ToList();
        if (options.DraftStatus is not null && !tp.Any(kv => kv.Key.Equals("Draft date", StringComparison.OrdinalIgnoreCase) || kv.Key.Equals("Notes", StringComparison.OrdinalIgnoreCase)))
            tp.Add(new("Notes", options.DraftStatus));
        if (tp.Count > 0)
        {
            foreach (var (key, value) in tp)
            {
                var lines = value.Split('\n');
                if (lines.Length == 1) sb.Append(key).Append(": ").Append(lines[0]).Append('\n');
                else
                {
                    sb.Append(key).Append(":\n");
                    foreach (var l in lines) sb.Append("    ").Append(l).Append('\n');
                }
            }
            sb.Append('\n');
        }

        foreach (var scene in scenes)
        {
            var heading = scene.Heading.Trim();
            if (!HeadingPrefix().IsMatch(heading)) heading = "." + heading;
            if (options.IncludeSceneNumbers && !string.IsNullOrWhiteSpace(scene.SceneNumber))
                heading += $" #{scene.SceneNumber}#";
            sb.Append(heading).Append("\n\n");
            if (options.IncludeIdMarkers && scene.Id is { } id)
                sb.Append("[[").Append(SceneExtractor.MarkerNote(id)).Append("]]\n\n");

            for (var i = 0; i < scene.Blocks.Count; i++)
            {
                var b = scene.Blocks[i];
                switch (b.Type)
                {
                    case FountainElementType.Character:
                        sb.Append(CharacterLine(b)).Append('\n');
                        // Contiguous parentheticals and dialogue follow without blank lines.
                        while (i + 1 < scene.Blocks.Count && scene.Blocks[i + 1].Type is FountainElementType.Parenthetical or FountainElementType.Dialogue)
                        {
                            i++;
                            sb.Append(scene.Blocks[i].Text.Trim()).Append('\n');
                        }
                        sb.Append('\n');
                        break;
                    case FountainElementType.Dialogue:
                    case FountainElementType.Parenthetical:
                        // Orphaned dialogue: write as forced action rather than invent a speaker.
                        sb.Append('!').Append(b.Text).Append("\n\n");
                        break;
                    case FountainElementType.Transition:
                        var t = b.Text.Trim();
                        sb.Append(t.EndsWith("TO:") && t == t.ToUpperInvariant() ? t : "> " + t).Append("\n\n");
                        break;
                    case FountainElementType.Centered:
                        sb.Append("> ").Append(b.Text.Trim()).Append(" <\n\n");
                        break;
                    case FountainElementType.Section:
                        sb.Append("# ").Append(b.Text.Trim()).Append("\n\n");
                        break;
                    case FountainElementType.Synopsis:
                        sb.Append("= ").Append(b.Text.Trim()).Append("\n\n");
                        break;
                    case FountainElementType.Note:
                        sb.Append("[[").Append(b.Text.Trim()).Append("]]\n\n");
                        break;
                    case FountainElementType.PageBreak:
                        sb.Append("===\n\n");
                        break;
                    case FountainElementType.Lyric:
                        sb.Append("~").Append(b.Text.Trim()).Append("\n\n");
                        break;
                    case FountainElementType.Boneyard:
                        sb.Append("/* ").Append(b.Text.Trim()).Append(" */\n\n");
                        break;
                    default:
                        sb.Append(ActionText(b.Text)).Append("\n\n");
                        break;
                }
            }
        }
        return sb.ToString().TrimEnd('\n') + "\n";
    }

    private static string CharacterLine(ExportBlock b)
    {
        var cue = b.Text.Trim();
        var name = cue.Contains('(') ? cue[..cue.IndexOf('(')] : cue;
        var forced = name.Trim() != name.Trim().ToUpperInvariant() || !name.Any(char.IsLetter);
        return (forced ? "@" : "") + cue + (b.Dual ? " ^" : "");
    }

    /// <summary>Forces action lines that would otherwise parse as headings, cues, transitions or markup.</summary>
    private static string ActionText(string text)
    {
        var lines = text.Split('\n');
        var first = lines[0].Trim();
        var needsForce =
            HeadingPrefix().IsMatch(first) ||
            (first.Length > 0 && first.Any(char.IsLetter) && first == first.ToUpperInvariant() && lines.Length > 1) ||
            first.StartsWith('.') || first.StartsWith('@') || first.StartsWith('>') || first.StartsWith('#') ||
            first.StartsWith('=') || first.StartsWith('~') || first.StartsWith('!') || first.StartsWith("[[") ||
            (first.EndsWith("TO:") && first == first.ToUpperInvariant());
        if (needsForce) lines[0] = "!" + lines[0];
        return string.Join('\n', lines);
    }
}
