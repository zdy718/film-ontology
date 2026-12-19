using System.Net;
using System.Text.Json.Nodes;
using FilmOS.Ontology.Model;
using Microsoft.EntityFrameworkCore;
using static FilmOS.IntegrationTests.JsonExt;

namespace FilmOS.IntegrationTests;

[Collection("api")]
public class AccessControlTests(FilmOsFactory f)
{
    [Fact] // FR-01, INT-09
    public async Task Non_members_get_404_and_viewers_cannot_write()
    {
        var owner = await Api.NewUserAsync(f, "Owner");
        var outsider = await Api.NewUserAsync(f, "Outsider");
        var viewer = await Api.NewUserAsync(f, "Viewer");
        var pid = await owner.NewProject();
        var idea = await owner.Post($"/api/projects/{pid}/ideas", new { title = "A father vanishes" }, HttpStatusCode.Created);
        await owner.ImportFountain(pid, "tlf.fountain", Fixture("the-last-frame.fountain"));

        foreach (var url in new[] { $"/api/projects/{pid}", $"/api/projects/{pid}/ideas", $"/api/projects/{pid}/objects/{idea.Id()}",
                     $"/api/projects/{pid}/objects/{idea.Id()}/provenance", $"/api/projects/{pid}/export", $"/api/projects/{pid}/import-runs" })
            Assert.Equal(HttpStatusCode.NotFound, await outsider.Status(HttpMethod.Get, url));
        await outsider.ImportFountain(pid, "x.fountain", "INT. X - DAY\n\nHi.", expect: HttpStatusCode.NotFound);
        Assert.Equal(HttpStatusCode.NotFound, await outsider.Status(HttpMethod.Post, $"/api/projects/{pid}/exports/fountain", new { }));

        await owner.Post($"/api/projects/{pid}/members", new { userId = viewer.UserId, role = "Viewer" });
        await viewer.Get($"/api/projects/{pid}/ideas");
        var problem = await viewer.Post($"/api/projects/{pid}/ideas", new { title = "nope" }, HttpStatusCode.Forbidden);
        Assert.Equal("forbidden", problem.S("code"));
        Assert.Equal(HttpStatusCode.Unauthorized, await f.CreateClient().GetAsync($"/api/projects/{pid}").ContinueWith(t => t.Result.StatusCode));
    }

    [Fact] // §16 cross-tenant integrity, enforced by the database itself
    public async Task Database_rejects_relations_across_projects()
    {
        var a = await Api.NewUserAsync(f, "A");
        var p1 = await a.NewProject("One");
        var p2 = await a.NewProject("Two");
        var e1 = await a.Post($"/api/projects/{p1}/events", new { title = "E1" }, HttpStatusCode.Created);
        var e2 = await a.Post($"/api/projects/{p2}/events", new { title = "E2" }, HttpStatusCode.Created);

        // Through the API: the foreign endpoint is not found in this project.
        await a.Post($"/api/projects/{p1}/relations", new { type = "PRECEDES", sourceId = e1.Id(), targetId = e2.Id() }, HttpStatusCode.NotFound);

        // Bypassing the service layer: the composite FK still refuses.
        await using var db = f.CreateDb();
        db.Relations.Add(new Relation { ProjectId = p1, Type = "PRECEDES", SourceId = e1.Id(), TargetId = e2.Id() });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}

[Collection("api")]
public class NarrativeTests(FilmOsFactory f)
{
    [Fact] // FR-02, INT-06
    public async Task Ideas_survive_unplaced_and_private_ideas_stay_private()
    {
        var writer = await Api.NewUserAsync(f, "Writer");
        var editor = await Api.NewUserAsync(f, "Editor");
        var pid = await writer.NewProject();
        await writer.Post($"/api/projects/{pid}/members", new { userId = editor.UserId, role = "Editor" });

        var shared = await writer.Post($"/api/projects/{pid}/ideas", new { title = "Shared fragment" }, HttpStatusCode.Created);
        var secret = await writer.Post($"/api/projects/{pid}/ideas", new { title = "Private doubt", visibility = "Private" }, HttpStatusCode.Created);

        var mine = (await writer.Get($"/api/projects/{pid}/ideas?unplaced=true")).A();
        Assert.Equal(2, mine.Count);
        var theirs = (await editor.Get($"/api/projects/{pid}/ideas")).A();
        Assert.Single(theirs);
        Assert.Equal(shared.Id(), theirs[0]!.Id());
        Assert.Equal(HttpStatusCode.NotFound, await editor.Status(HttpMethod.Get, $"/api/projects/{pid}/ideas/{secret.Id()}"));
        Assert.Equal(HttpStatusCode.NotFound, await editor.Status(HttpMethod.Get, $"/api/projects/{pid}/objects/{secret.Id()}"));
        var export = (await editor.Get($"/api/projects/{pid}/export")).ToJsonString();
        Assert.DoesNotContain("Private doubt", export);
        Assert.Contains("Shared fragment", export);
    }

    [Fact] // FR-03 + spec §6 temporal algorithms
    public async Task Typed_relations_validate_endpoints_and_reject_strict_cycles()
    {
        var u = await Api.NewUserAsync(f, "Writer");
        var pid = await u.NewProject();
        var e0 = (await u.Post($"/api/projects/{pid}/events", new { title = "Past betrayal" }, HttpStatusCode.Created)).Id();
        var e1 = (await u.Post($"/api/projects/{pid}/events", new { title = "Father disappears" }, HttpStatusCode.Created)).Id();
        var e2 = (await u.Post($"/api/projects/{pid}/events", new { title = "Elias investigates" }, HttpStatusCode.Created)).Id();
        var scene = (await u.Post($"/api/projects/{pid}/scenes", new { title = "Investigation" }, HttpStatusCode.Created)).Id();

        await u.Post($"/api/projects/{pid}/relations", new { type = "PRECEDES", sourceId = e0, targetId = e1 }, HttpStatusCode.Created);
        await u.Post($"/api/projects/{pid}/relations", new { type = "PRECEDES", sourceId = e1, targetId = e2 }, HttpStatusCode.Created);
        var cycle = await u.Post($"/api/projects/{pid}/relations", new { type = "PRECEDES", sourceId = e2, targetId = e0 }, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("relation_cycle", cycle.S("code"));
        Assert.Equal(4, cycle.A("cyclePath").Count);
        // A deliberate contradiction is allowed as a non-strict relation.
        await u.Post($"/api/projects/{pid}/relations", new { type = "PRECEDES", sourceId = e2, targetId = e0, strength = "Ambiguous", note = "unreliable narrator" }, HttpStatusCode.Created);

        var invalid = await u.Post($"/api/projects/{pid}/relations", new { type = "PRECEDES", sourceId = scene, targetId = e0 }, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("invalid_endpoints", invalid.S("code"));
        await u.Post($"/api/projects/{pid}/relations", new { type = "DEPICTS", sourceId = scene, targetId = e2 }, HttpStatusCode.Created);
        await u.Post($"/api/projects/{pid}/relations", new { type = "DEPICTS", sourceId = scene, targetId = e2 }, HttpStatusCode.Conflict);

        var chrono = await u.Get($"/api/projects/{pid}/chronology");
        Assert.Equal(new[] { e0, e1, e2 }, chrono.A("possibleOrder").Select(x => x!.GetValue<Guid>()).ToArray());
    }

    [Fact] // FR-04, FR-05, FR-09, spec §24 command semantics
    public async Task Reorder_and_branch_leave_chronology_and_original_order_intact()
    {
        var u = await Api.NewUserAsync(f, "Director");
        var project = await u.Post("/api/projects", new { title = "The Last Frame" }, HttpStatusCode.Created);
        var pid = project.Id();
        var main = project.G("defaultNarrativeVersionId");
        var scenes = new List<Guid>();
        foreach (var t in new[] { "S1 Investigation", "S2 Flashback", "S3 Confrontation" })
        {
            var s = (await u.Post($"/api/projects/{pid}/scenes", new { title = t, estimatedDurationSeconds = 60 }, HttpStatusCode.Created)).Id();
            scenes.Add(s);
            await u.Post($"/api/projects/{pid}/narrative-versions/{main}/items", new { sceneId = s }, HttpStatusCode.Created);
        }
        var e1 = (await u.Post($"/api/projects/{pid}/events", new { title = "E1" }, HttpStatusCode.Created)).Id();
        var e2 = (await u.Post($"/api/projects/{pid}/events", new { title = "E2", afterEventId = e1 }, HttpStatusCode.Created)).Id();
        var chronoBefore = (await u.Get($"/api/projects/{pid}/events")).ToJsonString();

        var va = await u.Get($"/api/projects/{pid}/narrative-versions/{main}");
        var branch = await u.Post($"/api/projects/{pid}/narrative-versions/{main}/branch", new { label = "V-B" }, HttpStatusCode.Created);
        var vb = await u.Get($"/api/projects/{pid}/narrative-versions/{branch.Id()}");
        var items = vb.A("items");
        var s3Item = items[2]!.Id();

        // V-B: S3 first. Use the spec's command shape with expectedVersion and an idempotency key.
        var key = Guid.NewGuid().ToString();
        var cmd = new { versionId = branch.Id(), itemId = s3Item, afterItemId = (Guid?)null, expectedVersion = vb["version"]!["version"]!.GetValue<long>(), idempotencyKey = key };
        var r1 = await u.Post($"/api/projects/{pid}/actions/reorder-narrative", cmd);
        var r2 = await u.Post($"/api/projects/{pid}/actions/reorder-narrative", cmd); // replay
        Assert.Equal(r1.G("changeId"), r2.G("changeId"));
        // Stale expected version → 409.
        var stale = await u.Post($"/api/projects/{pid}/actions/reorder-narrative",
            cmd with { idempotencyKey = Guid.NewGuid().ToString() }, HttpStatusCode.Conflict);
        Assert.Equal("version_conflict", stale.S("code"));

        var vbAfter = await u.Get($"/api/projects/{pid}/narrative-versions/{branch.Id()}");
        Assert.Equal(new[] { scenes[2], scenes[0], scenes[1] }, vbAfter.A("items").Select(i => i!.G("sceneId")).ToArray());
        var vaAfter = await u.Get($"/api/projects/{pid}/narrative-versions/{main}");
        Assert.Equal(va.A("items").ToJsonString(), vaAfter.A("items").ToJsonString()); // FR-05
        Assert.Equal(chronoBefore, (await u.Get($"/api/projects/{pid}/events")).ToJsonString()); // FR-04
        Assert.Equal(180, vaAfter["estimatedRuntimeSeconds"]!.GetValue<int>());

        var compare = await u.Get($"/api/projects/{pid}/narrative-versions/compare?a={main}&b={branch.Id()}");
        Assert.Equal(3, compare.A("entries").Count(e => e!.S("change") == "moved"));
        _ = e2;
    }
}

[Collection("api")]
public class ExternalRoundTripTests(FilmOsFactory f)
{
    [Fact] // Spec §40 stage-1 exit gate: INT-02, INT-03, INT-04, INT-05, INT-07
    public async Task Import_reorder_export_reimport_preserves_identity_without_duplicates()
    {
        var u = await Api.NewUserAsync(f, "Producer");
        var pid = await u.NewProject("The Last Frame");
        var fountain = Fixture("the-last-frame.fountain");

        // INT-02: external file through the adapter, not a native editor.
        var first = await u.ImportFountain(pid, "the-last-frame.fountain", fountain);
        Assert.Equal("Succeeded", first["run"]!.S("status"));
        var outcomes = first.A("scenes");
        Assert.Equal(3, outcomes.Count);
        Assert.All(outcomes, o => Assert.Equal("created", o!.S("outcome")));
        var ids = outcomes.Select(o => o!.G("sceneId")).ToArray();
        var characters = (await u.Get($"/api/projects/{pid}/characters")).A().Select(c => c!.S("name")).ToList();
        Assert.Equal(["Elias", "Father", "Marta"], characters.Order().ToList());

        // INT-05: identical file again → duplicate no-op, no new canonical scenes and no change events.
        int OutboxCount() { using var db = f.CreateDb(); return db.Outbox.Count(o => o.ProjectId == pid); }
        var eventsBefore = OutboxCount();
        var dup = await u.ImportFountain(pid, "the-last-frame.fountain", fountain);
        Assert.Equal("Duplicate", dup["run"]!.S("status"));
        Assert.Equal(eventsBefore, OutboxCount());
        Assert.Equal(3, (await u.Get($"/api/projects/{pid}/scenes")).A().Count);

        // INT-04: provenance carries hash, source revision, parser and mapping versions.
        var prov = await u.Get($"/api/projects/{pid}/objects/{ids[0]}/provenance");
        Assert.Equal("imported", prov.S("origin"));
        var rec = prov.A("records")[0]!;
        Assert.Equal(64, rec.S("artifactSha256").Length);
        Assert.StartsWith("filmos-fountain/", rec.S("parserVersion"));
        Assert.StartsWith("fountain-mapping/", rec.S("mappingVersion"));

        // Rearrange: V-B = S3 → S1 → S2, with S3 repeated as a closing occurrence (teaser + resolution).
        var main = first["run"]!.G("narrativeVersionId");
        var vb = await u.Post($"/api/projects/{pid}/narrative-versions/{main}/branch", new { label = "V-B" }, HttpStatusCode.Created);
        var items = (await u.Get($"/api/projects/{pid}/narrative-versions/{vb.Id()}")).A("items");
        await u.Post($"/api/projects/{pid}/actions/reorder-narrative", new { versionId = vb.Id(), itemId = items[2]!.Id(), afterItemId = (Guid?)null });
        await u.Post($"/api/projects/{pid}/narrative-versions/{vb.Id()}/items", new { sceneId = ids[2], label = "resolution" }, HttpStatusCode.Created);

        // INT-07: preview lists fidelity before export.
        var preview = await u.Post($"/api/projects/{pid}/exports/fountain/preview", new { narrativeVersionId = vb.Id() });
        Assert.NotEmpty(preview["fidelity"]!.A("fieldMappings"));
        var export = await u.Post($"/api/projects/{pid}/exports/fountain", new { narrativeVersionId = vb.Id() });
        var exported = export.S("fountain");
        Assert.Contains("[[filmos:scene=" + ids[2], exported);
        Assert.Contains("[[filmos:repeat=" + ids[2], exported);

        // Simulate an external editor: tweak dialogue in S1, then reimport.
        var edited = exported.Replace("You always did like puzzles.", "You always loved puzzles.");
        var re = await u.ImportFountain(pid, "the-last-frame-vb.fountain", edited);
        var reScenes = re.A("scenes");
        Assert.Equal(4, reScenes.Count);
        Assert.Equal(new[] { ids[2], ids[0], ids[1], ids[2] }, reScenes.Select(s => s!.G("sceneId")).ToArray()); // INT-03
        Assert.Equal("changed", reScenes[1]!.S("outcome"));
        Assert.Contains("blocks", reScenes[1]!.A("changedFields").Select(x => x!.GetValue<string>()));
        Assert.Equal(3, (await u.Get($"/api/projects/{pid}/scenes")).A().Count); // no duplicates
        Assert.Empty((await u.Get($"/api/projects/{pid}/reconciliation-cases?status=Open")).A());
    }

    [Fact] // spec §36: manifest-only identity when the external tool strips notes
    public async Task Companion_manifest_restores_identity_when_markers_are_stripped()
    {
        var u = await Api.NewUserAsync(f, "Writer");
        var pid = await u.NewProject();
        var first = await u.ImportFountain(pid, "tlf.fountain", Fixture("the-last-frame.fountain"));
        var ids = first.A("scenes").Select(o => o!.G("sceneId")).ToArray();
        var export = await u.Post($"/api/projects/{pid}/exports/fountain", new { });
        var stripped = string.Join('\n', export.S("fountain").Split('\n').Where(l => !l.StartsWith("[[filmos:")));
        stripped = stripped.Replace("Dust hangs in broken shafts of light.", "Dust hangs in shafts of light.");
        var re = await u.ImportFountain(pid, "tlf-external.fountain", stripped, export.S("manifest"));
        var scenes = re.A("scenes");
        Assert.Equal(ids, scenes.Select(s => s!.G("sceneId")).ToArray());
        Assert.Equal("manifest", scenes[0]!.S("method"));
    }

    [Fact] // INT-10 plus spec §32 change scenario
    public async Task Uncertain_match_becomes_review_case_and_resolution_preserves_identity()
    {
        var u = await Api.NewUserAsync(f, "Director");
        var pid = await u.NewProject();
        var first = await u.ImportFountain(pid, "tlf.fountain", Fixture("the-last-frame.fountain"));
        var s3 = first.A("scenes")[2]!.G("sceneId");

        // The director moves the confrontation and an external tool drops every identity marker.
        var revised = Fixture("the-last-frame.fountain")
            .Replace("EXT. FACTORY YARD - NIGHT", "EXT. FACTORY ROOF - NIGHT")
            .Replace("Rain hammers corrugated steel.", "Wind howls across the roof.");
        var re = await u.ImportFountain(pid, "tlf-rev2.fountain", revised);
        var outcome = re.A("scenes")[2]!;
        Assert.Equal("needs_review", outcome.S("outcome"));
        Assert.Equal("unchanged", re.A("scenes")[0]!.S("outcome"));

        var cases = (await u.Get($"/api/projects/{pid}/reconciliation-cases?status=Open")).A();
        var rc = Assert.Single(cases)!;
        Assert.Equal(s3, rc.A("candidates")[0]!.G("sceneId"));

        // Impact preview of the new revision before resolution (read-only).
        var impact = await u.Post($"/api/projects/{pid}/actions/preview-revision-impact", new { revisionId = re["run"]!.G("screenplayRevisionId") });
        Assert.NotEmpty(impact.A("unknowns")); // no requirements yet → cost impact unknown, not zero

        var resolved = await u.Post($"/api/projects/{pid}/reconciliation-cases/{rc.Id()}/resolve", new { resolution = "LinkExisting", sceneId = s3, expectedVersion = rc.L("version") });
        Assert.Equal("Resolved", resolved.S("status"));
        var scene = await u.Get($"/api/projects/{pid}/scenes/{s3}");
        Assert.Equal("EXT. FACTORY ROOF - NIGHT", scene["scene"]!.S("heading"));
        Assert.Equal(3, (await u.Get($"/api/projects/{pid}/scenes")).A().Count); // provisional scene retired
        var links = (await u.Get($"/api/projects/{pid}/relations?objectId={s3}")).A();
        Assert.Contains(links, l => l!.S("type") == "MERGED_INTO");
        await u.Post($"/api/projects/{pid}/reconciliation-cases/{rc.Id()}/resolve", new { resolution = "CreateNew" }, HttpStatusCode.Conflict);
    }

    [Fact] // spec §18 example: INT → EXT/NIGHT change flags setting assumptions
    public async Task Scene_change_preview_is_read_only_and_reports_paths()
    {
        var u = await Api.NewUserAsync(f, "Producer");
        var pid = await u.NewProject();
        var first = await u.ImportFountain(pid, "tlf.fountain", Fixture("the-last-frame.fountain"));
        var s1 = first.A("scenes")[0]!.G("sceneId");
        var before = (await u.Get($"/api/projects/{pid}/scenes/{s1}"))["scene"]!.ToJsonString();
        var preview = await u.Post($"/api/projects/{pid}/actions/preview-scene-change", new { sceneId = s1, proposedHeading = "EXT. ABANDONED FACTORY - NIGHT" });
        var fields = preview.A("diff")[0]!.A("changedFields").Select(x => x!.GetValue<string>()).ToList();
        Assert.Contains("setting", fields);
        Assert.Contains("timeOfDay", fields);
        Assert.DoesNotContain("location", fields);
        Assert.Contains(preview.A("impacted"), i => i!.S("objectType") == "Character" || i!.S("objectType") == "NarrativeItem");
        Assert.Equal(before, (await u.Get($"/api/projects/{pid}/scenes/{s1}"))["scene"]!.ToJsonString());
    }

    [Fact] // INT-08: one failed import does not block narrative editing
    public async Task Failed_import_does_not_affect_standalone_editing()
    {
        var u = await Api.NewUserAsync(f, "Writer");
        var pid = await u.NewProject();
        var bad = await u.ImportFountain(pid, "binary.fountain", "\0\0\0garbage", expect: HttpStatusCode.UnprocessableEntity);
        Assert.Equal("binary_content", bad.S("code"));
        await u.Post($"/api/projects/{pid}/ideas", new { title = "Still works" }, HttpStatusCode.Created);
        Assert.Single((await u.Get($"/api/projects/{pid}/ideas")).A());
    }
}

[Collection("api")]
public class OntologyExplorerTests(FilmOsFactory f)
{
    [Fact] // spec §38: records discoverable without opening the authoring tool
    public async Task Explorer_exposes_objects_links_graph_and_audit()
    {
        var u = await Api.NewUserAsync(f, "Studio");
        var pid = await u.NewProject();
        var first = await u.ImportFountain(pid, "tlf.fountain", Fixture("the-last-frame.fountain"));
        var s1 = first.A("scenes")[0]!.G("sceneId");

        var overview = await u.Get($"/api/projects/{pid}/overview");
        Assert.Equal(3, overview["objectCounts"]!["Scene"]!.GetValue<int>());
        var search = (await u.Get($"/api/projects/{pid}/objects?q=factory")).A();
        Assert.Contains(search, s => s!.Id() == s1);
        var detail = await u.Get($"/api/projects/{pid}/objects/{s1}");
        Assert.Contains(detail.A("links"), l => l!.S("type") == "FEATURES");
        Assert.True(detail["provenanceCount"]!.GetValue<int>() >= 1);
        var graph = await u.Get($"/api/projects/{pid}/graph?root={s1}&depth=2");
        Assert.True(graph.A("nodes").Count >= 2);
        Assert.NotEmpty((await u.Get($"/api/projects/{pid}/audit")).A());
    }

    [Fact]
    public async Task Promoting_an_idea_creates_linked_object_and_canvas_is_presentation_only()
    {
        var u = await Api.NewUserAsync(f, "Writer");
        var project = await u.Post("/api/projects", new { title = "Echo Line" }, HttpStatusCode.Created);
        var pid = project.Id();
        var idea = await u.Post($"/api/projects/{pid}/ideas", new { title = "A train that never arrived", body = "Opening image" }, HttpStatusCode.Created);
        var promoted = await u.Post($"/api/projects/{pid}/ideas/{idea.Id()}/promote", new { targetType = "StoryEvent" });
        Assert.Equal("Promoted", promoted["idea"]!.S("status"));
        var rels = (await u.Get($"/api/projects/{pid}/relations?objectId={idea.Id()}")).A();
        Assert.Equal("ELABORATES_TO", Assert.Single(rels)!.S("type"));

        var canvas = await u.Get($"/api/projects/{pid}/canvas");
        var saved = await u.Put($"/api/projects/{pid}/canvas", new
        {
            nodes = new Dictionary<string, object> { [idea.Id().ToString()] = new { x = 10, y = 20, collapsed = false } },
            expectedVersion = canvas.L("version"),
        });
        Assert.Equal(canvas.L("version") + 1, saved.L("version"));
        await u.Put($"/api/projects/{pid}/canvas", new { nodes = new Dictionary<string, object>(), expectedVersion = canvas.L("version") }, HttpStatusCode.Conflict);
        var versions = (await u.Get($"/api/projects/{pid}/narrative-versions")).A();
        Assert.Equal(0, versions[0]!["itemCount"]!.GetValue<int>()); // dragging never placed anything
    }
}
