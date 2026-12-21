using System.Net;
using System.Text.Json.Nodes;
using static FilmOS.IntegrationTests.JsonExt;

namespace FilmOS.IntegrationTests;

[Collection("api")]
public class ProductionTests(FilmOsFactory f)
{
    private async Task<(Api U, Guid Pid, Guid[] Scenes, Guid NarrativeVersion)> SeededAsync(string who)
    {
        var u = await Api.NewUserAsync(f, who);
        var pid = await u.NewProject("Production " + who);
        var import = await u.ImportFountain(pid, "the-last-frame.fountain", Fixture("the-last-frame.fountain"));
        return (u, pid, import.A("scenes").Select(s => s!.G("sceneId")).ToArray(), import["run"]!.G("narrativeVersionId"));
    }

    [Fact] // Screenwriter (spec §10): draft edits publish an immutable revision while scene identity survives
    public async Task Publishing_a_draft_creates_a_revision_and_keeps_scene_identity()
    {
        var (u, pid, ids, _) = await SeededAsync("Writer");
        // Imported scenes already carry page lengths for scheduling.
        var imported = (await u.Get($"/api/projects/{pid}/breakdown")).A();
        Assert.All(imported, b => Assert.True(b!["pageEighths"]!.GetValue<int>() > 0));
        var draft = await u.Get($"/api/projects/{pid}/script-drafts/mine");
        Assert.Equal("Private", draft.S("visibility"));
        var scenes = draft.A("scenes").Select(s => s!.DeepClone()).ToList();
        Assert.Equal(ids, scenes.Select(s => s.G("sceneId")).ToArray());

        // Edit scene 1, swap scenes 2 and 3, drop nothing, add a new scene at the end.
        scenes[0]["blocks"]!.AsArray().Add(new JsonObject { ["type"] = "action", ["text"] = "A new beat of action." });
        (scenes[1], scenes[2]) = (scenes[2], scenes[1]);
        var newId = Guid.CreateVersion7();
        scenes.Add(new JsonObject
        {
            ["sceneId"] = newId, ["heading"] = "EXT. HARBOR - NIGHT",
            ["blocks"] = new JsonArray(new JsonObject { ["type"] = "action", ["text"] = "Waves." }, new JsonObject { ["type"] = "character", ["text"] = "MARTA" },
                new JsonObject { ["type"] = "dialogue", ["text"] = "We should go." }),
        });
        var saved = await u.Put($"/api/projects/{pid}/script-drafts/{draft.Id()}", new { scenes, expectedVersion = draft.L("version") });
        var stale = await u.Status(HttpMethod.Put, $"/api/projects/{pid}/script-drafts/{draft.Id()}", new { title = "x", expectedVersion = draft.L("version") });
        Assert.Equal(HttpStatusCode.Conflict, stale);

        var pub = await u.Post($"/api/projects/{pid}/script-drafts/{draft.Id()}/publish", new { label = "Blue revision", expectedVersion = saved.L("version") });
        var changes = pub.A("changes").ToDictionary(c => c!.G("sceneId"), c => c!.S("change"));
        Assert.Equal("modified", changes[ids[0]]);
        Assert.Equal("new", changes[newId]);
        Assert.Contains(changes[ids[1]], new[] { "moved", "modified_and_moved" });

        var allScenes = (await u.Get($"/api/projects/{pid}/scenes")).A();
        Assert.Equal(4, allScenes.Count); // no duplicates of existing scenes
        Assert.Contains(allScenes, s => s!.Id() == newId && s!.S("heading") == "EXT. HARBOR - NIGHT");
        // Published text is what every product reads back: scene detail and page lengths both follow the new revision.
        var scene1 = await u.Get($"/api/projects/{pid}/scenes/{ids[0]}");
        Assert.Contains(scene1.A("blocks"), b => b!.S("text") == "A new beat of action.");
        var detailNew = await u.Get($"/api/projects/{pid}/scenes/{newId}");
        Assert.Equal(3, detailNew.A("blocks").Count);
        var after = (await u.Get($"/api/projects/{pid}/breakdown")).A();
        Assert.All(after, b => Assert.True(b!["pageEighths"]!.GetValue<int>() > 0));
        var revisions = (await u.Get($"/api/projects/{pid}/screenplay-revisions")).A();
        Assert.Contains(revisions, r => r!.S("label") == "Blue revision" && r!.S("origin") == "Native");

        // The new revision feeds the existing impact analysis.
        var impact = await u.Post($"/api/projects/{pid}/actions/preview-revision-impact", new { revisionId = pub.G("revisionId") });
        Assert.Contains(impact.A("diff"), d => d!.G("sceneId") == ids[0]);
    }

    [Fact] // Production Planner (spec §20 MVP): deterministic conflicts, locked baselines, revisioned call sheets
    public async Task Schedule_flags_unavailable_cast_and_call_sheets_are_revisioned()
    {
        var (u, pid, ids, _) = await SeededAsync("Planner");
        var elias = (await u.Get($"/api/projects/{pid}/characters")).A().First(c => c!.S("name") == "Elias")!;
        var actor = await u.Post($"/api/projects/{pid}/resources",
            new { category = "Cast", name = "Sam Rivera", characterId = elias.Id(), contact = "agent@example.test", rate = 1200m }, HttpStatusCode.Created);
        var loc = await u.Post($"/api/projects/{pid}/resources", new { category = "Location", name = "Old Mill", address = "1 Mill Lane" }, HttpStatusCode.Created);
        await u.Post($"/api/projects/{pid}/availability",
            new { resourceId = actor.Id(), startDate = "2027-03-02", endDate = "2027-03-02", status = "Unavailable", reason = "Prior booking" });

        var board = await u.Post($"/api/projects/{pid}/schedules", new { label = "Shooting schedule v1", startDate = "2027-03-01", days = 3, skipWeekends = true });
        var sid = board["schedule"]!.Id();
        var days = board.A("days");
        Assert.Equal(3, days.Count);
        Assert.Equal(3, board.A("unscheduled").Count);
        var day1 = days[0]!.Id();
        var day2 = days[1]!.Id();

        board = await u.Post($"/api/projects/{pid}/schedules/{sid}/works", new { sceneId = ids[0], shootingDayId = day2, estimatedMinutes = 300, locationResourceId = loc.Id() });
        Assert.Contains(board.A("issues"), i => i!.S("code") == "resource_unavailable" && i!.S("severity") == "error");
        var strip = board.A("days")[1]!.A("strips")[0]!;
        Assert.Single(strip.A("cast"));
        Assert.Equal("Sam Rivera", board.A("cast").First(c => c!.S("character") == "Elias")!.S("performer"));

        // Resolve by moving the strip to day 1; the conflict disappears.
        board = await u.Post($"/api/projects/{pid}/schedules/{sid}/works/{strip.G("workId")}/move", new { shootingDayId = day1 });
        Assert.DoesNotContain(board.A("issues"), i => i!.S("code") == "resource_unavailable");
        board = await u.Post($"/api/projects/{pid}/schedules/{sid}/works", new { sceneId = ids[1], shootingDayId = day1, estimatedMinutes = 600 });
        Assert.Contains(board.A("issues"), i => i!.S("code") == "day_overload");

        // Call sheets never leak private contact details and revisions supersede each other.
        var r1 = await u.Post($"/api/projects/{pid}/shooting-days/{day1}/call-sheets", new { notes = "First issue" });
        Assert.Equal(1, r1["revisionNumber"]!.GetValue<int>());
        Assert.DoesNotContain("agent@example.test", r1.ToJsonString());
        Assert.Contains("1 Mill Lane", r1["sheet"]!.A("locations")[0]!.GetValue<string>());
        var r2 = await u.Post($"/api/projects/{pid}/shooting-days/{day1}/call-sheets", new { notes = "Call moved" });
        Assert.Equal(2, r2["revisionNumber"]!.GetValue<int>());
        var revs = (await u.Get($"/api/projects/{pid}/shooting-days/{day1}/call-sheets")).A();
        Assert.Equal(["Issued", "Superseded"], revs.Select(r => r!.S("status")).ToArray());

        // A locked baseline rejects plan edits; a branch is free to change.
        await u.Patch($"/api/projects/{pid}/schedules/{sid}", new { state = "Locked" });
        await u.Post($"/api/projects/{pid}/schedules/{sid}/works", new { sceneId = ids[2], shootingDayId = day2 }, HttpStatusCode.Conflict);
        var branch = await u.Post($"/api/projects/{pid}/schedules/{sid}/branch", new { label = "Alt: weather cover" });
        Assert.Equal(2, branch.A("days")[0]!.A("strips").Count);
        Assert.Equal("Draft", branch["schedule"]!.S("state"));

        // Changing a scheduled scene reports operational impact.
        var impact = await u.Post($"/api/projects/{pid}/actions/preview-scene-change", new { sceneId = ids[0], proposedHeading = "EXT. FACTORY ROOF - NIGHT" });
        Assert.Contains(impact.A("operational"), o => o!.S("area") == "call_sheet");
    }

    [Fact] // Budget Manager (spec §21): unknown is not zero; approved budgets are baselines; scenarios do not mutate them
    public async Task Budget_keeps_unknown_rates_unknown_and_scenarios_leave_the_baseline_alone()
    {
        var (u, pid, _, _) = await SeededAsync("Accountant");
        var viewer = await Api.NewUserAsync(f, "Viewer");
        await u.Post($"/api/projects/{pid}/members", new { userId = viewer.UserId, role = "Viewer" });

        var b = await u.Post($"/api/projects/{pid}/budgets", new { name = "Production budget", currency = "usd", contingencyPercent = 10 });
        var bid = b["budget"]!.Id();
        Assert.Equal("USD", b["budget"]!.S("currency"));
        await viewer.Get($"/api/projects/{pid}/budgets", HttpStatusCode.Forbidden);

        b = await u.Post($"/api/projects/{pid}/budgets/{bid}/lines",
            new { accountCode = "2100", department = "Camera", description = "Camera package", quantity = 5, unit = "day", unitRate = 1000m, fringePercent = 0 });
        b = await u.Post($"/api/projects/{pid}/budgets/{bid}/lines",
            new { accountCode = "1300", department = "Cast", description = "Lead actor", quantity = 5, unit = "day", unitRate = 800m, fringePercent = 20, aboveTheLine = true });
        b = await u.Post($"/api/projects/{pid}/budgets/{bid}/lines", new { accountCode = "4500", department = "Locations", description = "Mill fee", quantity = 1, unit = "flat" });
        var totals = b["budget"]!["totals"]!;
        Assert.Equal(5000m + 4800m, totals["subtotal"]!.GetValue<decimal>()); // 5×800×1.2 = 4800
        Assert.Equal(980m, totals["contingency"]!.GetValue<decimal>());
        Assert.False(totals["complete"]!.GetValue<bool>());
        Assert.Equal(1, totals["unknownLines"]!.GetValue<int>());
        Assert.Null(b.A("lines").First(l => l!.S("accountCode") == "4500")!["estimate"]);

        await u.Patch($"/api/projects/{pid}/budgets/{bid}", new { status = "Approved" }, HttpStatusCode.UnprocessableEntity);
        var mill = b.A("lines").First(l => l!.S("accountCode") == "4500")!;
        await u.Patch($"/api/projects/{pid}/budgets/{bid}/lines/{mill.Id()}", new { unitRate = 2500m });
        b = await u.Patch($"/api/projects/{pid}/budgets/{bid}", new { status = "Approved" });
        Assert.Equal(13530m, b["budget"]!["totals"]!["total"]!.GetValue<decimal>()); // (5000+4800+2500)×1.1
        await u.Post($"/api/projects/{pid}/budgets/{bid}/lines", new { accountCode = "9999", department = "Misc", description = "Late add", quantity = 1, unit = "flat", unitRate = 1m },
            HttpStatusCode.Conflict);

        // Actuals and commitments are tracked separately from the estimate.
        var camera = b.A("lines").First(l => l!.S("accountCode") == "2100")!;
        b = await u.Post($"/api/projects/{pid}/budgets/{bid}/costs", new { budgetLineId = camera.Id(), kind = "Commitment", vendor = "Lens House", amount = 5200m });
        b = await u.Post($"/api/projects/{pid}/budgets/{bid}/costs", new { budgetLineId = camera.Id(), kind = "Actual", vendor = "Lens House", amount = 2600m });
        var cam = b.A("lines").First(l => l!.S("accountCode") == "2100")!;
        Assert.Equal(5200m, cam["committed"]!.GetValue<decimal>());
        Assert.Equal(5200m, cam["forecast"]!.GetValue<decimal>());
        Assert.Contains(b.A("warnings"), w => w!.GetValue<string>().Contains("commitments exceed"));

        var scenario = await u.Post($"/api/projects/{pid}/budgets/{bid}/scenarios",
            new { name = "Two extra days", overrides = new[] { new { lineId = camera.Id(), quantity = 7m } } });
        Assert.Equal("Scenario", scenario["budget"]!.S("kind"));
        var cmp = await u.Get($"/api/projects/{pid}/budgets/compare?a={bid}&b={scenario["budget"]!.Id()}");
        Assert.Equal(2200m, cmp["totalDelta"]!.GetValue<decimal>()); // 2000 × 1.1 contingency
        var baseline = await u.Get($"/api/projects/{pid}/budgets/{bid}");
        Assert.Equal(13530m, baseline["budget"]!["totals"]!["total"]!.GetValue<decimal>());
    }

    [Fact] // Budget Manager (spec §21): comparison pairs lines by the strongest evidence first and never mislabels a removed line
    public async Task Budget_comparison_reports_a_removed_line_as_removed_not_as_a_change_to_its_neighbour()
    {
        var (u, pid, _, _) = await SeededAsync("Comparer");
        async Task<(Guid Id, JsonNode Report)> BudgetAsync(string name, params (string Code, string Dept, string Desc, decimal Rate)[] rows)
        {
            var b = await u.Post($"/api/projects/{pid}/budgets", new { name, currency = "USD", contingencyPercent = 0 });
            foreach (var r in rows)
                b = await u.Post($"/api/projects/{pid}/budgets/{b["budget"]!.Id()}/lines",
                    new { accountCode = r.Code, department = r.Dept, description = r.Desc, quantity = 1, unit = "flat", unitRate = r.Rate });
            return (b["budget"]!.Id(), b);
        }

        // Three lines share account 3500 / Locations; the scenario removes the middle one.
        var (aId, a) = await BudgetAsync("Baseline",
            ("3500", "Locations", "House fee", 1500m), ("3500", "Locations", "Wave tank", 9500m), ("3500", "Locations", "Permits", 2400m),
            ("3900", "Catering", "Catering (45 people)", 7700m));
        var tank = a.A("lines").First(l => l!.S("description") == "Wave tank")!;
        var scenario = await u.Post($"/api/projects/{pid}/budgets/{aId}/scenarios",
            new { name = "No tank", overrides = new[] { new { lineId = tank.Id(), remove = true } } });
        var cmp = await u.Get($"/api/projects/{pid}/budgets/compare?a={aId}&b={scenario["budget"]!.Id()}");
        var changes = cmp.A("lines").Where(l => l!.S("change") != "same").Select(l => $"{l!.S("change")}:{l!.S("description")}").ToList();
        Assert.Equal(["removed:Wave tank"], changes);
        Assert.Equal(-9500m, cmp["totalDelta"]!.GetValue<decimal>());

        // A reworded line that is the only one left in its account and department still pairs up instead of showing as removed + added.
        var (bId, _) = await BudgetAsync("Reworded",
            ("3500", "Locations", "House fee", 1500m), ("3500", "Locations", "Wave tank", 9500m), ("3500", "Locations", "Permits", 2400m),
            ("3900", "Catering", "Catering, 45 people", 8000m));
        var reworded = await u.Get($"/api/projects/{pid}/budgets/compare?a={aId}&b={bId}");
        var catering = Assert.Single(reworded.A("lines"), l => l!.S("accountCode") == "3900")!;
        Assert.Equal("changed", catering.S("change"));
        Assert.Equal(300m, catering["delta"]!.GetValue<decimal>());
    }

    [Fact] // Phase 6 gate: script → shot → take → media → editorial placement traces end to end
    public async Task Shots_takes_and_media_trace_back_to_the_scene_and_export_to_otio()
    {
        var (u, pid, ids, nv) = await SeededAsync("Editor");
        var shot = await u.Post($"/api/projects/{pid}/shots",
            new { sceneId = ids[0], description = "Wide on factory floor", size = "WS", movement = "Static", estimatedSetupMinutes = 45, frames = new[] { new { id = Guid.NewGuid(), caption = "Elias enters" } } },
            HttpStatusCode.Created);
        var number = shot.S("number");
        Assert.False(string.IsNullOrEmpty(number));
        var cover = (await u.Get($"/api/projects/{pid}/coverage")).A().First(c => c!.G("sceneId") == ids[0])!;
        Assert.Equal(1, cover["shotCount"]!.GetValue<int>());

        var t1 = await u.Post($"/api/projects/{pid}/takes", new { shotId = shot.Id(), status = "NoGood", notes = "Boom in shot" }, HttpStatusCode.Created);
        var t2 = await u.Post($"/api/projects/{pid}/takes", new { shotId = shot.Id(), status = "Circled", durationSeconds = 42 }, HttpStatusCode.Created);
        Assert.Equal(2, t2["takeNumber"]!.GetValue<int>());
        await u.Post($"/api/projects/{pid}/takes", new { shotId = shot.Id(), takeNumber = 2 }, HttpStatusCode.Conflict);
        Assert.Equal("Shot", (await u.Get($"/api/projects/{pid}/shots/{shot.Id()}")).S("status"));

        var ingest = await u.Post($"/api/projects/{pid}/media-assets/manifest", new
        {
            entries = new object[]
            {
                new { name = "A001C002.mov", uri = "s3://dailies/A001C002.mov", slate = number, take = 2, camera = "A", codec = "ProRes 4444" },
                new { name = "A001C003.mov", uri = "s3://dailies/A001C003.mov", slate = "99Z", take = 1 },
                new { name = "A001C002.mov", uri = "s3://dailies/A001C002.mov", slate = number, take = 2 },
            },
        });
        Assert.Equal(2, ingest["created"]!.GetValue<int>());
        Assert.Equal(1, ingest["linkedToTakes"]!.GetValue<int>());
        Assert.Equal(1, ingest["duplicates"]!.GetValue<int>());
        Assert.Single(ingest.A("unmatched"));
        await u.Post($"/api/projects/{pid}/media-assets", new { name = "bad", uri = "javascript:alert(1)" }, HttpStatusCode.UnprocessableEntity);

        var seq = await u.Post($"/api/projects/{pid}/editorial-sequences", new { name = "Assembly", narrativeVersionId = nv, defaultSceneSeconds = 60 }, HttpStatusCode.Created);
        Assert.Equal(3, seq.A("clips").Count(c => c!.S("trackId") == "V1"));
        var otio = JsonNode.Parse((await u.Get($"/api/projects/{pid}/editorial-sequences/{seq["sequence"]!.Id()}/otio")).S("otio"))!;
        Assert.Equal("Timeline.1", otio.S("OTIO_SCHEMA"));

        var trace = await u.Get($"/api/projects/{pid}/scenes/{ids[0]}/trace");
        var take = trace.A("shots")[0]!.A("takes").First(t => t!["take"]!.G("id") == t2.Id())!;
        Assert.Single(take.A("media"));
        Assert.NotEmpty(trace.A("clips"));
        Assert.DoesNotContain(trace.A("gaps"), g => g!.GetValue<string>().Contains("Circled take"));
        _ = t1;

        // New object types are visible in the ontology explorer.
        var obj = await u.Get($"/api/projects/{pid}/objects/{shot.Id()}");
        Assert.Contains(obj.A("links"), l => l!.S("type") == "CAPTURES");
    }
}
