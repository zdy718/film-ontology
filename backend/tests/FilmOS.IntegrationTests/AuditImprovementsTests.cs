using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using FilmOS.Application.Production;
using FilmOS.Infrastructure.Outbox;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Model;
using FilmOS.Ontology.Relations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using static FilmOS.IntegrationTests.JsonExt;

namespace FilmOS.IntegrationTests;

[Collection("api")]
public class AuditImprovementsTests(FilmOsFactory f)
{
    private async Task<(Api U, Guid Pid, Guid[] Scenes, Guid NarrativeVersion)> SeededAsync(string who)
    {
        var u = await Api.NewUserAsync(f, who);
        var pid = await u.NewProject("Audit " + who);
        var import = await u.ImportFountain(pid, "the-last-frame.fountain", Fixture("the-last-frame.fountain"));
        return (u, pid, import.A("scenes").Select(s => s!.G("sceneId")).ToArray(), import["run"]!.G("narrativeVersionId"));
    }

    [Fact] // Bug #1: Dev auth endpoints and X-FilmOS-User header must be disabled outside Development
    public async Task Production_environment_disables_dev_auth_endpoints_and_header()
    {
        using var prodFactory = f.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        var client = prodFactory.CreateClient();

        var devCreate = await client.PostAsJsonAsync("/api/dev/users", new { displayName = "Mallory" });
        Assert.Equal(HttpStatusCode.NotFound, devCreate.StatusCode);

        var devList = await client.GetAsync("/api/dev/users");
        Assert.Equal(HttpStatusCode.NotFound, devList.StatusCode);

        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/projects");
        req.Headers.Add("X-FilmOS-User", Guid.NewGuid().ToString());
        var res = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);

        // Security headers are present on responses.
        Assert.True(res.Headers.TryGetValues("X-Content-Type-Options", out var nosniff));
        Assert.Contains("nosniff", nosniff);
        Assert.True(res.Headers.TryGetValues("X-Frame-Options", out var xfo));
        Assert.Contains("DENY", xfo);
    }

    [Fact] // Bug #4 & Resource field access: private objects never leak into audit/overview; editors see resource restricted fields, viewers do not
    public async Task Private_visibility_does_not_leak_and_resource_restricted_fields_respect_role()
    {
        var owner = await Api.NewUserAsync(f, "OwnerPriv");
        var editor = await Api.NewUserAsync(f, "EditorPriv");
        var viewer = await Api.NewUserAsync(f, "ViewerPriv");
        var pid = await owner.NewProject("Privacy Test");
        await owner.Post($"/api/projects/{pid}/members", new { userId = editor.UserId, role = "Editor" });
        await owner.Post($"/api/projects/{pid}/members", new { userId = viewer.UserId, role = "Viewer" });

        // Owner creates a private idea and a private narrative version + item.
        var privateIdea = await owner.Post($"/api/projects/{pid}/ideas", new { title = "Secret twist", visibility = "Private" }, HttpStatusCode.Created);
        var privateVersion = await owner.Post($"/api/projects/{pid}/narrative-versions", new { label = "Secret draft" }, HttpStatusCode.Created);
        await owner.Patch($"/api/projects/{pid}/narrative-versions/{privateVersion.Id()}", new { visibility = "Private", expectedVersion = privateVersion.L("version") });
        var privateItem = await owner.Post($"/api/projects/{pid}/narrative-versions/{privateVersion.Id()}/items", new { label = "Secret beat" }, HttpStatusCode.Created);

        // Editor and Viewer cannot see the private idea, private version, or private item in audit or overview.
        var viewerAudit = (await viewer.Get($"/api/projects/{pid}/audit?limit=100")).A();
        Assert.DoesNotContain(viewerAudit, a => a!["objectId"]?.GetValue<Guid>() == privateIdea.Id());
        Assert.DoesNotContain(viewerAudit, a => a!["objectId"]?.GetValue<Guid>() == privateVersion.Id());
        Assert.DoesNotContain(viewerAudit, a => a!["objectId"]?.GetValue<Guid>() == privateItem.Id());

        var ownerOverview = await owner.Get($"/api/projects/{pid}/overview");
        var viewerOverview = await viewer.Get($"/api/projects/{pid}/overview");
        Assert.True(ownerOverview["narrativeVersions"]!.GetValue<int>() > viewerOverview["narrativeVersions"]!.GetValue<int>());

        // Audit action and objectType filters work cleanly.
        var filtered = (await owner.Get($"/api/projects/{pid}/audit?action=idea.&objectType=Idea")).A();
        Assert.NotEmpty(filtered);
        Assert.All(filtered, a => Assert.StartsWith("idea.", a!.S("action")));

        // Resource restricted fields visible to Owner and Editor, redacted for Viewer.
        var res = await owner.Post($"/api/projects/{pid}/resources",
            new { category = "Cast", name = "Lead Actor", contact = "agent@secret.test", address = "42 Stage Way", rate = 2500m, currency = "USD" },
            HttpStatusCode.Created);

        var editorObj = await editor.Get($"/api/projects/{pid}/objects/{res.Id()}");
        Assert.Equal("agent@secret.test", editorObj["fields"]!["contact"]!.GetValue<string>());
        Assert.Equal(2500m, editorObj["fields"]!["rate"]!.GetValue<decimal>());

        var viewerObj = await viewer.Get($"/api/projects/{pid}/objects/{res.Id()}");
        Assert.Null(viewerObj["fields"]!["contact"]);
        Assert.Null(viewerObj["fields"]!["address"]);
        Assert.Null(viewerObj["fields"]!["rate"]);
    }

    [Fact] // Bug #2, #16, Sequence cycle detection, narrative item removal
    public async Task Narrative_rebalance_beforeEventId_sequence_cycles_and_item_removal_work()
    {
        var u = await Api.NewUserAsync(f, "Structurer");
        var pid = await u.NewProject("Narrative Ops");

        // Bug #16: Move StoryEvent with beforeEventId.
        var e1 = await u.Post($"/api/projects/{pid}/events", new { title = "First" }, HttpStatusCode.Created);
        var e2 = await u.Post($"/api/projects/{pid}/events", new { title = "Second", afterEventId = e1.Id() }, HttpStatusCode.Created);
        var e3 = await u.Post($"/api/projects/{pid}/events", new { title = "Third", afterEventId = e2.Id() }, HttpStatusCode.Created);
        await u.Post($"/api/projects/{pid}/events/{e3.Id()}/move", new { beforeEventId = e1.Id(), expectedVersion = e3.L("version") });
        var events = (await u.Get($"/api/projects/{pid}/events")).A();
        Assert.Equal([e3.Id(), e1.Id(), e2.Id()], events.Select(e => e!.Id()).ToArray());

        // Sequence cycle detection.
        var s1 = await u.Post($"/api/projects/{pid}/sequences", new { title = "Act I" }, HttpStatusCode.Created);
        var s2 = await u.Post($"/api/projects/{pid}/sequences", new { title = "Seq 1", parentId = s1.Id() }, HttpStatusCode.Created);
        await u.Patch($"/api/projects/{pid}/sequences/{s1.Id()}", new { parentId = s2.Id(), expectedVersion = s1.L("version") }, HttpStatusCode.UnprocessableEntity);

        // Bug #2: Transactional rebalance + updateVersion + removeItem.
        var v = await u.Post($"/api/projects/{pid}/narrative-versions", new { label = "Cut 1" }, HttpStatusCode.Created);
        var i1 = await u.Post($"/api/projects/{pid}/narrative-versions/{v.Id()}/items", new { label = "Beat A" }, HttpStatusCode.Created);
        var i2 = await u.Post($"/api/projects/{pid}/narrative-versions/{v.Id()}/items", new { label = "Beat B", afterItemId = i1.Id() }, HttpStatusCode.Created);
        var i3 = await u.Post($"/api/projects/{pid}/narrative-versions/{v.Id()}/items", new { label = "Beat C", afterItemId = i2.Id() }, HttpStatusCode.Created);

        var rebalanced = await u.Post($"/api/projects/{pid}/narrative-versions/{v.Id()}/rebalance", new { });
        Assert.Equal([i1.Id(), i2.Id(), i3.Id()], rebalanced.A("items").Select(x => x!.Id()).ToArray());

        var deleteStatus = await u.Status(HttpMethod.Delete, $"/api/projects/{pid}/narrative-versions/{v.Id()}/items/{i2.Id()}");
        Assert.Equal(HttpStatusCode.NoContent, deleteStatus);
        var afterDelete = await u.Get($"/api/projects/{pid}/narrative-versions/{v.Id()}");
        Assert.Equal([i1.Id(), i3.Id()], afterDelete.A("items").Select(x => x!.Id()).ToArray());
    }

    [Fact] // Bug #3, #17, Export Outline, Revision detail, Live Connections
    public async Task Export_uses_scene_latest_revision_and_connections_and_revisions_report_live_data()
    {
        var (u, pid, ids, nv) = await SeededAsync("Exporter");

        // Publish a native draft editing Scene 1 text while keeping Scene 2 untouched.
        var draft = await u.Get($"/api/projects/{pid}/script-drafts/mine");
        var scenes = draft.A("scenes").Select(s => s!.DeepClone()).ToList();
        scenes[0]["blocks"]!.AsArray().Add(new JsonObject { ["type"] = "action", ["text"] = "UNIQUE_REV2_MARKER_LINE." });
        var saved = await u.Put($"/api/projects/{pid}/script-drafts/{draft.Id()}", new { scenes, expectedVersion = draft.L("version") });
        var pub = await u.Post($"/api/projects/{pid}/script-drafts/{draft.Id()}/publish", new { label = "Rev 2", expectedVersion = saved.L("version") });

        // Bug #3: Fountain export must include the latest revision text for Scene 1 (not first revision).
        var exported = await u.Post($"/api/projects/{pid}/exports/fountain", new { narrativeVersionId = nv, mode = "Screenplay", includeIdMarkers = true });
        Assert.Contains("UNIQUE_REV2_MARKER_LINE.", exported.S("fountain"));

        // Outline mode works cleanly.
        var outline = await u.Post($"/api/projects/{pid}/exports/fountain/preview", new { narrativeVersionId = nv, mode = "Outline", includeIdMarkers = false });
        Assert.True(outline["fidelity"]!["scenesExported"]!.GetValue<int>() >= 3);

        // Screenplay revision detail returns full blocks.
        var revDetail = await u.Get($"/api/projects/{pid}/screenplay-revisions/{pub.G("revisionId")}");
        Assert.Equal("Rev 2", revDetail.S("label"));
        Assert.Contains(revDetail.A("scenes")[0]!.A("blocks"), b => b!.S("text") == "UNIQUE_REV2_MARKER_LINE.");

        // Connections endpoint reports live Fountain connection with run count and bound objects.
        var conns = (await u.Get($"/api/projects/{pid}/connections")).A();
        Assert.NotEmpty(conns);
        Assert.Equal("fountain-file", conns[0]!.S("connectorType"));
        Assert.True(conns[0]!["runCount"]!.GetValue<int>() >= 1);
        Assert.True(conns[0]!["boundObjects"]!.GetValue<int>() >= 3);
    }

    [Fact] // Bug #5, #8, Object Change Simulation
    public async Task Revision_impact_isolates_per_scene_changed_fields_reaches_clips_and_simulates_object_change()
    {
        var (u, pid, ids, nv) = await SeededAsync("Impactor");

        // Attach a requirement to Scene 1 and a requirement to Scene 2.
        var req1 = await u.Post($"/api/projects/{pid}/requirements", new { sceneId = ids[0], category = "Location", name = "Factory interior rig" }, HttpStatusCode.Created);
        var req2 = await u.Post($"/api/projects/{pid}/requirements", new { sceneId = ids[1], category = "Prop", name = "Desk lamp" }, HttpStatusCode.Created);

        // Place scenes in a PreCut sequence so EditorialClips reference Scene 1.
        await u.Post($"/api/projects/{pid}/editorial-sequences", new { name = "Rough Cut", narrativeVersionId = nv, defaultSceneSeconds = 30 }, HttpStatusCode.Created);

        // Publish a revision changing Scene 1's setting (INT -> EXT NIGHT) and ONLY dialogue on Scene 2.
        var draft = await u.Get($"/api/projects/{pid}/script-drafts/mine");
        var scenes = draft.A("scenes").Select(s => s!.DeepClone()).ToList();
        scenes[0]["heading"] = "EXT. ABANDONED WAREHOUSE - NIGHT";
        scenes[1]["blocks"]!.AsArray().Add(new JsonObject { ["type"] = "action", ["text"] = "A quiet pause." });
        var saved = await u.Put($"/api/projects/{pid}/script-drafts/{draft.Id()}", new { scenes, expectedVersion = draft.L("version") });
        var pub = await u.Post($"/api/projects/{pid}/script-drafts/{draft.Id()}/publish", new { label = "Pink rev", expectedVersion = saved.L("version") });

        var impact = await u.Post($"/api/projects/{pid}/actions/preview-revision-impact", new { revisionId = pub.G("revisionId") });
        var impactedById = impact.A("impacted").ToDictionary(i => i!.G("objectId"), i => i!);

        // Bug #5: Scene 1 requirement is DefinitelyStale (setting changed), Scene 2 requirement is ONLY PotentiallyAffected!
        Assert.Equal("DefinitelyStale", impactedById[req1.Id()].S("class"));
        Assert.Equal("PotentiallyAffected", impactedById[req2.Id()].S("class"));

        // Bug #8: PreCut Clip referencing Scene 1 is reached via ClipUses synthetic edge!
        Assert.Contains(impact.A("impacted"), i => i!.S("objectType") == "Clip");

        // Object change simulator works for any canonical object (e.g. Scene retirement).
        var objPreview = await u.Post($"/api/projects/{pid}/actions/preview-object-change",
            new { objectId = ids[0], changeKind = "retire", changedFields = new[] { "status", "setting" } });
        Assert.Contains(objPreview.A("impacted"), i => i!.G("objectId") == req1.Id());
    }

    [Fact] // Bug #10, #14, CSV Exports
    public async Task Shot_canonical_sizes_and_csv_formula_neutralization_preserve_negative_numbers()
    {
        var (u, pid, ids, _) = await SeededAsync("CsvTester");

        // Bug #10: Canonical shot sizes preserved and Purpose > 32 rejected.
        var s1 = await u.Post($"/api/projects/{pid}/shots", new { sceneId = ids[0], description = "Hands on lever", size = "insert", purpose = "Detail beat" }, HttpStatusCode.Created);
        var s2 = await u.Post($"/api/projects/{pid}/shots", new { sceneId = ids[0], description = "Two shot", size = "2-shot", purpose = "Dialogue" }, HttpStatusCode.Created);
        Assert.Equal("Insert", s1.S("size"));
        Assert.Equal("Detail beat", s1.S("purpose"));
        Assert.Equal("2-shot", s2.S("size"));
        await u.Post($"/api/projects/{pid}/shots", new { sceneId = ids[0], description = "Bad purpose", purpose = new string('x', 40) }, HttpStatusCode.UnprocessableEntity);

        // Bug #14: Negative numeric literals (e.g. under-budget variance) stay numeric while formulas are neutralized.
        var directCsv = ProjectQuery.Csv([
            new object?[] { "Val", "Formula1", "Formula2", "NegFormula" },
            new object?[] { -500.25m, "=SUM(A1:A2)", "+CMD|' /C calc'!A0", "-@SUM(A1)" },
        ]);
        Assert.Contains("-500.25", directCsv);
        Assert.DoesNotContain("'-500.25", directCsv);
        Assert.Contains("'=SUM(A1:A2)", directCsv);
        Assert.Contains("'+CMD|", directCsv);
        Assert.Contains("'-@SUM(A1)", directCsv);

        var b = await u.Post($"/api/projects/{pid}/budgets", new { name = "CSV Test Budget", currency = "USD" });
        var bid = b["budget"]!.Id();
        var withLines = await u.Post($"/api/projects/{pid}/budgets/{bid}/lines",
            new { accountCode = "9100", department = "Camera", description = "Lens rental", quantity = 1, unit = "flat", unitRate = 1000m });
        var lineId = withLines.A("lines")[0]!.Id();
        await u.Post($"/api/projects/{pid}/budgets/{bid}/costs",
            new { budgetLineId = lineId, kind = "Actual", vendor = "Rental Co", amount = 500m });
        await u.Post($"/api/projects/{pid}/budgets/{bid}/lines",
            new { accountCode = "9200", department = "Misc", description = "=CMD|' /C calc'!A0", quantity = 1, unit = "flat", unitRate = 100m });

        var csvRes = await u.Http.GetAsync($"/api/projects/{pid}/budgets/{bid}/export.csv");
        csvRes.EnsureSuccessStatusCode();
        var csv = await csvRes.Content.ReadAsStringAsync();
        Assert.Contains(",-500.00", csv);
        Assert.DoesNotContain(",'-500.00", csv);
        Assert.Contains("'=CMD|", csv);

        // New CSV endpoints respond cleanly with text/csv.
        var breakdownCsv = await u.Http.GetAsync($"/api/projects/{pid}/breakdown.csv");
        breakdownCsv.EnsureSuccessStatusCode();
        Assert.Contains("text/csv", breakdownCsv.Content.Headers.ContentType?.MediaType);

        var takesCsv = await u.Http.GetAsync($"/api/projects/{pid}/takes.csv");
        takesCsv.EnsureSuccessStatusCode();
        Assert.Contains("Scene,Shot,Slate", await takesCsv.Content.ReadAsStringAsync());
    }

    [Fact] // Bug #9, #13, Schedule cross-unit double-booking & turnaround, Editorial split/ripple, Post CRUD
    public async Task Production_schedule_budget_set_editorial_and_post_edge_cases()
    {
        var (u, pid, ids, nv) = await SeededAsync("LineProducer");
        var elias = (await u.Get($"/api/projects/{pid}/characters")).A().First(c => c!.S("name") == "Elias")!;
        var actor = await u.Post($"/api/projects/{pid}/resources", new { category = "Cast", name = "Pat Vance", characterId = elias.Id(), rate = 900m, currency = "USD" }, HttpStatusCode.Created);

        // Requirement suggest -> allocate -> deallocate.
        var suggested = await u.Post($"/api/projects/{pid}/requirements/suggest", new { });
        Assert.True(suggested["proposed"]!.GetValue<int>() > 0);
        var req = suggested.A("requirements")[0]!;
        var alloc = await u.Post($"/api/projects/{pid}/requirements/{req.Id()}/allocations", new { resourceId = actor.Id(), quantity = 1 });
        var allocId = alloc.A("allocations")[0]!.Id();
        var deallocStatus = await u.Status(HttpMethod.Delete, $"/api/projects/{pid}/requirements/{req.Id()}/allocations/{allocId}");
        Assert.Equal(HttpStatusCode.OK, deallocStatus);

        // Schedule: cross-unit double-booking + short turnaround (<10h) + CSV export.
        var board = await u.Post($"/api/projects/{pid}/schedules", new { label = "Dual Unit", startDate = "2027-04-01", days = 1 });
        var sid = board["schedule"]!.Id();
        var dayMain = board.A("days")[0]!.Id();
        board = await u.Patch($"/api/projects/{pid}/schedules/{sid}/days/{dayMain}", new { callTime = "14:00", wrapTime = "23:00" });
        board = await u.Post($"/api/projects/{pid}/schedules/{sid}/days", new { date = "2027-04-01", unit = "Second", callTime = "08:00", wrapTime = "18:00" });
        var daySecond = board.A("days").First(d => d!.S("unit") == "Second")!.Id();
        board = await u.Post($"/api/projects/{pid}/schedules/{sid}/days", new { date = "2027-04-02", unit = "Main", callTime = "06:00", wrapTime = "16:00" });

        // Place two scenes featuring Elias (or allocate actor to scene 2) on same date across Main and Second units.
        var r2 = await u.Post($"/api/projects/{pid}/requirements", new { sceneId = ids[1], category = "Cast", name = "Elias stunt double" }, HttpStatusCode.Created);
        await u.Post($"/api/projects/{pid}/requirements/{r2.Id()}/allocations", new { resourceId = actor.Id() });
        board = await u.Post($"/api/projects/{pid}/schedules/{sid}/works", new { sceneId = ids[0], shootingDayId = dayMain });
        board = await u.Post($"/api/projects/{pid}/schedules/{sid}/works", new { sceneId = ids[1], shootingDayId = daySecond });

        Assert.Contains(board.A("issues"), i => i!.S("code") == "resource_double_booked" && i!.S("severity") == "error");
        Assert.Contains(board.A("issues"), i => i!.S("code") == "short_turnaround" && i!.S("severity") == "warning");

        var schedCsv = await u.Http.GetAsync($"/api/projects/{pid}/schedules/{sid}/export.csv");
        schedCsv.EnsureSuccessStatusCode();
        Assert.Contains("Day,Date,Unit", await schedCsv.Content.ReadAsStringAsync());

        // Bug #9: Overnight shoot overtime variance (scheduled wrap 23:00, actual wrap 01:30 = +150 min).
        var dpr = await u.Put($"/api/projects/{pid}/shooting-days/{dayMain}/daily-report",
            new { actualCall = "14:00", firstShot = "14:30", wrap = "01:30", submit = true });
        Assert.Contains(dpr.A("variances"), v => v!.GetValue<string>().Contains("Wrapped 150 min over schedule"));

        // Direct helper sanity checks for overnight wrap.
        Assert.Equal(690, SetService.ElapsedMinutes(new TimeOnly(14, 0), new TimeOnly(1, 30)));
        Assert.Equal(150, SetService.SignedMinutesDiff(new TimeOnly(23, 0), new TimeOnly(1, 30)));

        var dprCsv = await u.Http.GetAsync($"/api/projects/{pid}/shooting-days/{dayMain}/daily-report.csv");
        dprCsv.EnsureSuccessStatusCode();
        Assert.Contains("Variances", await dprCsv.Content.ReadAsStringAsync());

        // Bug #13: Cross-currency budget comparison returns NonComparableReason = "currency_mismatch" and null totalDelta.
        var bUsd = await u.Post($"/api/projects/{pid}/budgets", new { name = "USD Plan", currency = "USD" });
        var bEur = await u.Post($"/api/projects/{pid}/budgets", new { name = "EUR Plan", currency = "EUR" });
        var usdId = bUsd["budget"]!.Id();
        var eurId = bEur["budget"]!.Id();
        await u.Post($"/api/projects/{pid}/budgets/{usdId}/lines", new { accountCode = "1000", department = "Cast", description = "Lead", quantity = 1, unit = "flat", unitRate = 1000m });
        await u.Post($"/api/projects/{pid}/budgets/{eurId}/lines", new { accountCode = "1000", department = "Cast", description = "Lead", quantity = 1, unit = "flat", unitRate = 1000m });
        var cmp = await u.Get($"/api/projects/{pid}/budgets/compare?a={usdId}&b={eurId}");
        Assert.Equal("currency_mismatch", cmp.S("nonComparableReason"));
        Assert.Null(cmp["totalDelta"]);

        // Derive budget from schedule (day-rate resource line updates from 5 days -> scheduled cast days).
        await u.Post($"/api/projects/{pid}/budgets/{usdId}/lines",
            new { accountCode = "1001", department = "Cast", description = "Pat Vance days", quantity = 5m, unit = "day", unitRate = 900m, resourceId = actor.Id() });
        await u.Patch($"/api/projects/{pid}/budgets/{usdId}", new { scheduleVersionId = sid });
        var derived = await u.Post($"/api/projects/{pid}/budgets/{usdId}/derive-from-schedule?apply=true", new { });
        Assert.NotEmpty(derived.A("changes"));
        Assert.True(derived["applied"]!.GetValue<bool>());

        // Editorial: SplitClip & ripple delete.
        var seq = await u.Post($"/api/projects/{pid}/editorial-sequences", new { name = "Cut B", narrativeVersionId = nv, defaultSceneSeconds = 10 }, HttpStatusCode.Created);
        var seqId = seq["sequence"]!.Id();
        var firstClip = seq.A("clips").First(c => c!.S("trackId") == "V1")!;
        var splitAt = firstClip["startFrame"]!.GetValue<long>() + (firstClip["durationFrames"]!.GetValue<long>() / 2);
        var afterSplit = await u.Post($"/api/projects/{pid}/editorial-sequences/{seqId}/clips/{firstClip.Id()}/split", new { atFrame = splitAt });
        Assert.Equal(4, afterSplit.A("clips").Count(c => c!.S("trackId") == "V1"));
        var delRes = await u.Send(HttpMethod.Delete, $"/api/projects/{pid}/editorial-sequences/{seqId}/clips/{firstClip.Id()}?ripple=true", null, HttpStatusCode.OK);
        Assert.Equal(3, delRes.A("clips").Count(c => c!.S("trackId") == "V1"));

        // Post Studio full CRUD: MediaAsset + proxyOfId, ReviewNote (in+out on sequence and asset), PostTask (shot+asset), Deliverable, RightsRecord.
        var shot = await u.Post($"/api/projects/{pid}/shots", new { sceneId = ids[0], description = "Hero close-up", size = "CU" }, HttpStatusCode.Created);
        var master = await u.Post($"/api/projects/{pid}/media-assets", new { kind = "Master", name = "Master_v1.mov", uri = "s3://masters/master_v1.mov", shotId = shot.Id() });
        var proxy = await u.Post($"/api/projects/{pid}/media-assets", new { kind = "Proxy", name = "Master_v1_proxy.mp4", uri = "s3://proxies/master_v1.mp4", proxyOfId = master.Id() });
        Assert.Equal(master.Id(), proxy.G("proxyOfId"));

        var note = await u.Post($"/api/projects/{pid}/review-notes", new { assetId = master.Id(), inFrame = 24, outFrame = 96, text = "Trim head", category = "Picture" });
        Assert.Equal(96, note["outFrame"]!.GetValue<long>());

        var task = await u.Post($"/api/projects/{pid}/post-tasks", new { kind = "Vfx", title = "Wire removal", sceneId = ids[0], shotId = shot.Id(), assetId = master.Id() });
        Assert.Equal(shot.Id(), task.G("shotId"));
        Assert.Equal(master.Id(), task.G("assetId"));

        var deliv = await u.Post($"/api/projects/{pid}/deliverables", new { name = "Festival DCP", format = "4K SMPTE DCP", assetId = master.Id(), checksum = "sha256:abc" });
        var delivUpd = await u.Patch($"/api/projects/{pid}/deliverables/{deliv.Id()}", new { status = "Delivered", expectedVersion = deliv.L("version") });
        Assert.Equal("Delivered", delivUpd.S("status"));

        var rights = await u.Post($"/api/projects/{pid}/rights", new { item = "Opening score", kind = "Music", licensor = "Studio Pub", status = "Requested", fee = 5000m });
        var rightsUpd = await u.Patch($"/api/projects/{pid}/rights/{rights.Id()}", new { status = "Cleared", expectedVersion = rights.L("version") });
        Assert.Equal("Cleared", rightsUpd.S("status"));
    }

    [Fact] // ADR-0004: OutboxDispatcher processes pending events and replays dead-lettered rows
    public async Task Outbox_dispatcher_processes_events_and_replays_dead_letters()
    {
        var u = await Api.NewUserAsync(f, "OutboxRunner");
        var pid = await u.NewProject("Outbox Test");
        await u.Post($"/api/projects/{pid}/scenes", new { title = "Outbox Scene" }, HttpStatusCode.Created);

        var deadId = Guid.NewGuid();
        using (var db = f.CreateDb())
        {
            db.Outbox.Add(new OutboxMessage
            {
                Id = deadId,
                ProjectId = pid,
                EventType = "SyntheticDeadLetter",
                OccurredAt = DateTimeOffset.UtcNow,
                Attempts = 10,
                LastError = "Transient failure",
            });
            await db.SaveChangesAsync();
        }

        var scopeFactory = f.Services.GetRequiredService<IServiceScopeFactory>();
        var dispatcher = new OutboxDispatcher(scopeFactory, new OutboxOptions { MaxAttempts = 10, BatchSize = 100 }, NullLogger<OutboxDispatcher>.Instance);

        var processed = await dispatcher.DispatchBatchAsync(CancellationToken.None);
        Assert.True(processed >= 1);

        using (var db = f.CreateDb())
        {
            var dead = await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == deadId);
            Assert.Null(dead.ProcessedAt);
        }

        var replayed = await dispatcher.ReplayDeadLettersAsync(pid, CancellationToken.None);
        Assert.Equal(1, replayed);

        var processedAfterReplay = await dispatcher.DispatchBatchAsync(CancellationToken.None);
        Assert.True(processedAfterReplay >= 1);

        using (var db = f.CreateDb())
        {
            var healed = await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == deadId);
            Assert.NotNull(healed.ProcessedAt);
            Assert.Null(healed.LastError);
        }
    }

    [Fact] // Spec §29 Scale benchmark: 150 scenes, 1,500 ontology nodes, 5,000 relations
    public async Task Scale_150_scenes_1500_nodes_5000_relations_stays_responsive()
    {
        var u = await Api.NewUserAsync(f, "ScaleTester");
        var pid = await u.NewProject("Feature Scale Benchmark");

        var now = DateTimeOffset.UtcNow;
        var sceneIds = new List<Guid>(150);
        var eventIds = new List<Guid>(1350);

        using (var db = f.CreateDb())
        {
            var regRows = new List<OntologyObject>(1500);
            var scenes = new List<Scene>(150);
            for (var i = 0; i < 150; i++)
            {
                var id = Guid.CreateVersion7();
                sceneIds.Add(id);
                regRows.Add(new OntologyObject { Id = id, ProjectId = pid, ObjectType = ObjectType.Scene, CreatedAt = now });
                scenes.Add(new Scene
                {
                    Id = id,
                    ProjectId = pid,
                    SceneNumber = (i + 1).ToString(),
                    Title = $"Scene {i + 1:D3} - Action Beat",
                    Heading = i % 2 == 0 ? $"INT. LOCATION {i % 20} - DAY" : $"EXT. STREET {i % 20} - NIGHT",
                    Setting = i % 2 == 0 ? "INT" : "EXT",
                    TimeOfDay = i % 2 == 0 ? "DAY" : "NIGHT",
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }

            var events = new List<StoryEvent>(1350);
            for (var i = 0; i < 1350; i++)
            {
                var id = Guid.CreateVersion7();
                eventIds.Add(id);
                regRows.Add(new OntologyObject { Id = id, ProjectId = pid, ObjectType = ObjectType.StoryEvent, CreatedAt = now });
                events.Add(new StoryEvent
                {
                    Id = id,
                    ProjectId = pid,
                    Title = $"Story Event {i + 1:D4}",
                    ChronologyKey = $"{i + 1:D6}",
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }

            var rels = new List<Relation>(5000);
            // Connect each scene to ~9 events via DEPICTS (1,350 edges) and wire CAUSES edges among events (3,650 edges) = 5,000 relations.
            for (var i = 0; i < 1350; i++)
            {
                rels.Add(new Relation
                {
                    Id = Guid.CreateVersion7(),
                    ProjectId = pid,
                    Type = RelationTypes.Depicts,
                    SourceId = sceneIds[i % 150],
                    SourceType = ObjectType.Scene,
                    TargetId = eventIds[i],
                    TargetType = ObjectType.StoryEvent,
                    Strength = RelationStrength.Strict,
                    Status = RelationStatus.Asserted,
                    Origin = Origin.User,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }
            for (var i = 0; i < 3650; i++)
            {
                var stride = (i / 1350) + 1;
                var srcIdx = i % 1350;
                var dstIdx = (srcIdx + stride) % 1350;
                var src = eventIds[srcIdx];
                var dst = eventIds[dstIdx];
                rels.Add(new Relation
                {
                    Id = Guid.CreateVersion7(),
                    ProjectId = pid,
                    Type = RelationTypes.Causes,
                    SourceId = src,
                    SourceType = ObjectType.StoryEvent,
                    TargetId = dst,
                    TargetType = ObjectType.StoryEvent,
                    Strength = RelationStrength.Strict,
                    Status = RelationStatus.Asserted,
                    Origin = Origin.User,
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }

            db.OntologyObjects.AddRange(regRows);
            db.Scenes.AddRange(scenes);
            db.StoryEvents.AddRange(events);
            db.Relations.AddRange(rels);
            await db.SaveChangesAsync();
        }

        var sw = Stopwatch.StartNew();
        var objects = (await u.Get($"/api/projects/{pid}/objects?limit=200")).A();
        var searchMs = sw.ElapsedMilliseconds;
        Assert.Equal(200, objects.Count);
        Assert.True(searchMs < 5000, $"Object search took {searchMs}ms on 1,500-node project");

        sw.Restart();
        var graph = await u.Get($"/api/projects/{pid}/graph?root={sceneIds[0]}&depth=2&maxNodes=200");
        var graphMs = sw.ElapsedMilliseconds;
        Assert.NotEmpty(graph.A("nodes"));
        Assert.NotEmpty(graph.A("edges"));
        Assert.True(graphMs < 5000, $"Graph traversal took {graphMs}ms on 5,000-relation project");

        sw.Restart();
        var impact = await u.Post($"/api/projects/{pid}/actions/preview-scene-change",
            new { sceneId = sceneIds[0], proposedHeading = "EXT. ROOFTOP - NIGHT", maxDepth = 3 });
        var impactMs = sw.ElapsedMilliseconds;
        Assert.NotEmpty(impact.A("impacted"));
        Assert.True(impactMs < 5000, $"Impact preview took {impactMs}ms on 5,000-relation project");
    }
}
