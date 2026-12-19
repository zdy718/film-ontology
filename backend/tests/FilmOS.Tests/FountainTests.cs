using FilmOS.Integrations.Fountain;
using FilmOS.Integrations.Identity;

namespace FilmOS.Tests;

public class FountainParserTests
{
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "fountain", name));

    [Fact]
    public void Parses_the_last_frame_fixture()
    {
        var doc = FountainParser.Parse(Fixture("the-last-frame.fountain"));
        var script = SceneExtractor.Extract(doc);

        Assert.Equal("The Last Frame", doc.TitlePage.First(kv => kv.Key == "Title").Value);
        Assert.Equal(3, script.Scenes.Count);
        var s1 = script.Scenes[0];
        Assert.Equal("INT. ABANDONED FACTORY - DAY", s1.Heading);
        Assert.Equal("INT", s1.Parsed.Setting);
        Assert.Equal("ABANDONED FACTORY", s1.Parsed.Location);
        Assert.Equal("DAY", s1.Parsed.TimeOfDay);
        Assert.Equal(["ELIAS"], s1.Characters);
        Assert.Contains(s1.Elements, e => e.Type == FountainElementType.Parenthetical && e.Text == "(calling out)");
        Assert.Contains(s1.Elements, e => e.Type == FountainElementType.Transition && e.Text == "CUT TO:");
        Assert.Equal("Elias searches the factory where his father was last seen.", s1.Synopsis);
        Assert.Equal(["ACT ONE"], s1.SectionPath);

        var s2 = script.Scenes[1];
        Assert.Equal("FAMILY HOME - NIGHT", s2.Parsed.Location); // multi-dash: the last segment is the time of day
        Assert.Equal("FLASHBACK", s2.Parsed.TimeOfDay);
        Assert.Equal(["FATHER", "MARTA"], s2.Characters);

        var s3 = script.Scenes[2];
        Assert.Equal("EXT", s3.Parsed.Setting);
        Assert.Equal(2, s3.Elements.Count(e => e.Type == FountainElementType.Character && e.Dual));
    }

    [Fact]
    public void Parses_forced_elements_and_notes()
    {
        var doc = FountainParser.Parse(Fixture("nonlinear-ambiguous.fountain"));
        var script = SceneExtractor.Extract(doc);
        Assert.Equal(3, script.Scenes.Count);
        Assert.Equal("THE STATION PLATFORM", script.Scenes[0].Heading);
        Assert.Contains(doc.Elements, e => e.Type == FountainElementType.SceneHeading && e.Forced);
        Assert.Contains(script.Scenes[1].Elements, e => e.Type == FountainElementType.Action && e.Forced && e.Text == "THE BOARD RESETS.");
        Assert.Contains(script.Scenes[1].Elements, e => e.Type == FountainElementType.Character && e.Text == "OPERATOR (V.O.)");
        Assert.Equal(["OPERATOR"], script.Scenes[1].Characters);
        Assert.Contains(script.Scenes[2].Elements, e => e.Type == FountainElementType.Note);
        Assert.Contains(script.Scenes[2].Elements, e => e.Type == FountainElementType.Centered && e.Text == "THE END");
    }

    [Fact]
    public void Handles_edge_cases_without_throwing()
    {
        var input = "\uFEFFINT. HOUSE - DAY #12A#\r\n\r\n/* cut this\r\nscene */\r\n\r\nCAFÉ OWNER\r\nBonjour! ☕\r\n\r\n===\r\n\r\n~La la la\r\n\r\n[[unclosed note\r\n";
        var doc = FountainParser.Parse(input);
        var script = SceneExtractor.Extract(doc);
        var scene = Assert.Single(script.Scenes);
        Assert.Equal("12A", scene.SceneNumber);
        Assert.Equal("INT. HOUSE - DAY", scene.Heading);
        Assert.Contains(scene.Elements, e => e.Type == FountainElementType.Boneyard);
        Assert.Contains(scene.Elements, e => e.Type == FountainElementType.Dialogue && e.Text.Contains('☕'));
        Assert.Contains(scene.Elements, e => e.Type == FountainElementType.PageBreak);
        Assert.Contains(scene.Elements, e => e.Type == FountainElementType.Lyric);
        Assert.Contains(doc.Diagnostics, d => d.Code == "unclosed_note");
    }

    [Fact]
    public void Script_without_headings_reports_diagnostic()
    {
        var doc = FountainParser.Parse("Just some notes about an idea.\n\nAnother line.");
        Assert.Empty(SceneExtractor.Extract(doc).Scenes);
        Assert.Contains(doc.Diagnostics, d => d.Code == "no_scene_headings");
    }

    [Fact]
    public void Fingerprint_ignores_whitespace_scene_numbers_and_id_markers()
    {
        var a = SceneExtractor.Fingerprint("INT. HOUSE - DAY", [("action", "He  waits.")]);
        var b = SceneExtractor.Fingerprint("int.  house – day", [("action", "He waits."), ("note", "filmos:scene=6f1c1f74-7f6b-4a43-9d0c-3a7f8a9f0e11")]);
        Assert.Equal(a, b);
        var c = SceneExtractor.Fingerprint("INT. HOUSE - DAY", [("action", "He leaves.")]);
        Assert.NotEqual(a, c);
    }
}

public class FountainRoundTripTests
{
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "fountain", name));

    /// <summary>FR-06: supported blocks survive a semantic round trip (not byte-identical).</summary>
    [Theory]
    [InlineData("the-last-frame.fountain")]
    [InlineData("nonlinear-ambiguous.fountain")]
    public void Parse_write_parse_preserves_supported_semantics(string fixture)
    {
        var first = SceneExtractor.Extract(FountainParser.Parse(Fixture(fixture)));
        var ids = first.Scenes.Select(_ => Guid.NewGuid()).ToList();
        var written = FountainWriter.Write(first.TitlePage,
            first.Scenes.Select((s, i) => new ExportScene(ids[i], s.Heading, s.SceneNumber,
                s.Elements.Select(e => new ExportBlock(e.Type, e.Text, e.Dual)).ToList())).ToList(),
            new ExportOptions(IncludeIdMarkers: true));
        var second = SceneExtractor.Extract(FountainParser.Parse(written));

        Assert.Equal(first.Scenes.Count, second.Scenes.Count);
        for (var i = 0; i < first.Scenes.Count; i++)
        {
            Assert.Equal(first.Scenes[i].Fingerprint, second.Scenes[i].Fingerprint);
            Assert.Equal(ids[i], second.Scenes[i].MarkerId);
            Assert.Equal(first.Scenes[i].Characters, second.Scenes[i].Characters);
        }
        Assert.Equal(first.TitlePage.Count, second.TitlePage.Count);
    }

    [Fact]
    public void Writer_forces_ambiguous_elements()
    {
        var text = FountainWriter.Write([], [new ExportScene(null, "THE VOID", null,
        [
            new ExportBlock(FountainElementType.Action, "INT. NOT A HEADING"),
            new ExportBlock(FountainElementType.Character, "McGregor"),
            new ExportBlock(FountainElementType.Dialogue, "Hello."),
            new ExportBlock(FountainElementType.Transition, "SMASH CUT"),
        ])], new ExportOptions(IncludeIdMarkers: false));
        var scene = Assert.Single(SceneExtractor.Extract(FountainParser.Parse(text)).Scenes);
        Assert.Equal("THE VOID", scene.Heading);
        Assert.Equal([FountainElementType.Action, FountainElementType.Character, FountainElementType.Dialogue, FountainElementType.Transition],
            scene.Elements.Select(e => e.Type).ToList());
    }
}

public class SceneMatcherTests
{
    private static ExistingScene Existing(Guid id, string heading, string fp, string text, string[]? chars = null) =>
        new(id, heading, fp, chars ?? [], null, null, text, false);

    private static IncomingScene Incoming(int ord, string heading, string fp, string text, Guid? marker = null, string[]? chars = null) =>
        new(ord, heading, fp, chars ?? [], marker, null, null, null, text);

    [Fact]
    public void Markers_and_fingerprints_match_reordered_scenes() // INT-03
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        var existing = new[] { Existing(a, "INT. A - DAY", "fa", "alpha"), Existing(b, "INT. B - DAY", "fb", "beta") };
        var decisions = SceneMatcher.Match([Incoming(1, "INT. B - DAY", "fb", "beta"), Incoming(2, "INT. A - DAY", "fa-edited", "alpha", marker: a)], existing);
        Assert.Equal((MatchKind.Matched, b, "fingerprint"), (decisions[0].Kind, decisions[0].SceneId!.Value, decisions[0].Method));
        Assert.Equal((MatchKind.Matched, a, "marker"), (decisions[1].Kind, decisions[1].SceneId!.Value, decisions[1].Method));
    }

    [Fact]
    public void Edited_scene_without_marker_becomes_review_case_not_silent_merge() // INT-10
    {
        var a = Guid.NewGuid();
        var existing = new[] { Existing(a, "INT. FACTORY - DAY", "f1", "Elias searches the factory with a flashlight", ["ELIAS"]) };
        var d = Assert.Single(SceneMatcher.Match([Incoming(1, "EXT. FACTORY - NIGHT", "f2", "Elias searches the factory yard with a flashlight", chars: ["ELIAS"])], existing));
        Assert.Equal(MatchKind.Ambiguous, d.Kind);
        Assert.Null(d.SceneId);
        Assert.Equal(a, d.Candidates.First().SceneId);
    }

    [Fact]
    public void Title_alone_never_matches()
    {
        var a = Guid.NewGuid();
        var existing = new[] { Existing(a, "INT. KITCHEN - DAY", "f1", "completely different words here") };
        var d = Assert.Single(SceneMatcher.Match([Incoming(1, "INT. KITCHEN - DAY", "f2", "unrelated content nothing shared")], existing));
        Assert.NotEqual(MatchKind.Matched, d.Kind);
    }

    [Fact]
    public void Duplicate_marker_is_flagged_as_possible_split()
    {
        var a = Guid.NewGuid();
        var decisions = SceneMatcher.Match(
            [Incoming(1, "INT. A - DAY", "x1", "one", marker: a), Incoming(2, "INT. A - DAY", "x2", "two", marker: a)],
            [Existing(a, "INT. A - DAY", "x0", "zero")]);
        Assert.Equal(MatchKind.Matched, decisions[0].Kind);
        Assert.Equal(MatchKind.Ambiguous, decisions[1].Kind);
    }

    [Fact]
    public void Unrelated_scene_is_new()
    {
        var d = Assert.Single(SceneMatcher.Match([Incoming(1, "EXT. MOON - NIGHT", "m", "astronaut floats")],
            [Existing(Guid.NewGuid(), "INT. KITCHEN - DAY", "k", "toast burns")]));
        Assert.Equal(MatchKind.New, d.Kind);
    }
}
