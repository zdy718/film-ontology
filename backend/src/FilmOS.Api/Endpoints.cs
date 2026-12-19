using FilmOS.Application.Common;
using FilmOS.Application.Integrations;
using FilmOS.Application.Narrative;
using FilmOS.Application.Ontology;
using FilmOS.Application.Projects;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Integrations.Connectors;
using FilmOS.Integrations.Model;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Api;

public sealed record DevUserRequest(string DisplayName, string? Email);

public sealed record ReorderNarrativeCommand(Guid VersionId, Guid ItemId, Guid? AfterItemId, long? ExpectedVersion, string? IdempotencyKey);

public sealed record PreviewRevisionImpactCommand(Guid RevisionId, int? MaxDepth);

public sealed record ScreenplayRevisionDto(Guid Id, string Label, string Origin, int SceneCount, Guid? ParentId, string Checksum, DateTimeOffset CreatedAt);

public sealed record JsonImportRequest(string? FileName, string Content, string? Manifest, bool? CreateNarrativeVersion, string? NarrativeVersionLabel, string? IdempotencyKey);

public static class Endpoints
{
    private const string IdempotencyHeader = "Idempotency-Key";

    public static void MapFilmOsEndpoints(this IEndpointRouteBuilder app, bool enableDevAuth = false)
    {
        var api = app.MapGroup("/api");

        // ---------- Identity (development only, ADR-0005) ----------
        if (enableDevAuth)
        {
            api.MapPost("/dev/users", (DevUserRequest r, UserService s, CancellationToken ct) => s.CreateDevUserAsync(r.DisplayName, r.Email, ct)).WithTags("Dev");
            api.MapGet("/dev/users", (UserService s, CancellationToken ct) => s.ListDevUsersAsync(ct)).WithTags("Dev");
        }
        api.MapGet("/me", async (RequestContext ctx, UserService s, CancellationToken ct) =>
            await s.GetAsync(ctx.RequireUser(), ct) is { } u ? Results.Ok(u) : Results.Unauthorized()).WithTags("Identity");

        // ---------- Platform metadata ----------
        api.MapGet("/relation-types", () => RelationService.Types()).WithTags("Ontology");
        api.MapGet("/connector-types", () => new[] { FountainConnector.Manifest }).WithTags("Integrations");

        // ---------- Projects ----------
        var projects = api.MapGroup("/projects").WithTags("Projects");
        projects.MapGet("/", (ProjectService s, CancellationToken ct) => s.ListMineAsync(ct));
        projects.MapPost("/", async (CreateProjectRequest r, ProjectService s, CancellationToken ct) =>
        {
            var p = await s.CreateAsync(r, ct);
            return Results.Created($"/api/projects/{p.Id}", p);
        });
        projects.MapGet("/{id:guid}", (Guid id, ProjectService s, CancellationToken ct) => s.GetAsync(id, ct));
        projects.MapPatch("/{id:guid}", (Guid id, UpdateProjectRequest r, ProjectService s, CancellationToken ct) => s.UpdateAsync(id, r, ct));
        projects.MapGet("/{id:guid}/members", (Guid id, ProjectService s, CancellationToken ct) => s.ListMembersAsync(id, ct));
        projects.MapPost("/{id:guid}/members", (Guid id, AddMemberRequest r, ProjectService s, CancellationToken ct) => s.AddMemberAsync(id, r, ct));
        projects.MapDelete("/{id:guid}/members/{userId:guid}", async (Guid id, Guid userId, ProjectService s, CancellationToken ct) =>
        {
            await s.RemoveMemberAsync(id, userId, ct);
            return Results.NoContent();
        });

        var p = api.MapGroup("/projects/{projectId:guid}");

        // ---------- Ideas ----------
        var ideas = p.MapGroup("/ideas").WithTags("Narrative: ideas");
        ideas.MapGet("/", (Guid projectId, IdeaStatus? status, bool? unplaced, IdeaService s, CancellationToken ct) => s.ListAsync(projectId, status, unplaced ?? false, ct));
        ideas.MapPost("/", async (Guid projectId, CreateIdeaRequest r, IdeaService s, CancellationToken ct) => Results.Created("", await s.CreateAsync(projectId, r, ct)));
        ideas.MapGet("/{id:guid}", (Guid projectId, Guid id, IdeaService s, CancellationToken ct) => s.GetAsync(projectId, id, ct));
        ideas.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpdateIdeaRequest r, IdeaService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));
        ideas.MapPost("/{id:guid}/promote", (Guid projectId, Guid id, PromoteIdeaRequest r, IdeaService s, CancellationToken ct) => s.PromoteAsync(projectId, id, r, ct));

        // ---------- Story events & chronology ----------
        var events = p.MapGroup("/events").WithTags("Narrative: story events");
        events.MapGet("/", (Guid projectId, bool? includeRetired, StoryEventService s, CancellationToken ct) => s.ListAsync(projectId, includeRetired ?? false, ct));
        events.MapPost("/", async (Guid projectId, CreateStoryEventRequest r, StoryEventService s, CancellationToken ct) => Results.Created("", await s.CreateAsync(projectId, r, ct)));
        events.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpdateStoryEventRequest r, StoryEventService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));
        events.MapPost("/{id:guid}/move", (Guid projectId, Guid id, MoveEventRequest r, StoryEventService s, CancellationToken ct) => s.MoveAsync(projectId, id, r, ct));
        p.MapGet("/chronology", (Guid projectId, RelationService s, CancellationToken ct) => s.ChronologyAsync(projectId, ct)).WithTags("Narrative: story events");

        // ---------- Scenes, characters, sequences ----------
        var scenes = p.MapGroup("/scenes").WithTags("Narrative: scenes");
        scenes.MapGet("/", (Guid projectId, bool? includeRetired, SceneService s, CancellationToken ct) => s.ListAsync(projectId, includeRetired ?? false, ct));
        scenes.MapPost("/", async (Guid projectId, CreateSceneRequest r, SceneService s, CancellationToken ct) => Results.Created("", await s.CreateAsync(projectId, r, ct)));
        scenes.MapGet("/{id:guid}", (Guid projectId, Guid id, SceneService s, CancellationToken ct) => s.GetAsync(projectId, id, ct));
        scenes.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpdateSceneRequest r, SceneService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));

        var characters = p.MapGroup("/characters").WithTags("Narrative: characters");
        characters.MapGet("/", (Guid projectId, CharacterService s, CancellationToken ct) => s.ListAsync(projectId, ct));
        characters.MapPost("/", async (Guid projectId, UpsertCharacterRequest r, CharacterService s, CancellationToken ct) => Results.Created("", await s.CreateAsync(projectId, r, ct)));
        characters.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpsertCharacterRequest r, CharacterService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));

        var sequences = p.MapGroup("/sequences").WithTags("Narrative: sequences");
        sequences.MapGet("/", (Guid projectId, SequenceService s, CancellationToken ct) => s.ListAsync(projectId, ct));
        sequences.MapPost("/", async (Guid projectId, UpsertSequenceRequest r, SequenceService s, CancellationToken ct) => Results.Created("", await s.CreateAsync(projectId, r, ct)));
        sequences.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpsertSequenceRequest r, SequenceService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));

        // ---------- Relations ----------
        var relations = p.MapGroup("/relations").WithTags("Ontology: relations");
        relations.MapGet("/", (Guid projectId, Guid? objectId, string? type, bool? includeInactive, RelationService s, CancellationToken ct) =>
            s.ListAsync(projectId, objectId, type, includeInactive ?? false, ct));
        relations.MapPost("/", async (Guid projectId, CreateRelationRequest r, RelationService s, CancellationToken ct) => Results.Created("", await s.CreateAsync(projectId, r, ct)));
        relations.MapPatch("/{id:guid}", (Guid projectId, Guid id, UpdateRelationRequest r, RelationService s, CancellationToken ct) => s.UpdateAsync(projectId, id, r, ct));
        relations.MapDelete("/{id:guid}", async (Guid projectId, Guid id, long? expectedVersion, RelationService s, CancellationToken ct) =>
        {
            await s.RetireAsync(projectId, id, expectedVersion, ct);
            return Results.NoContent();
        });

        // ---------- Narrative versions ----------
        var nv = p.MapGroup("/narrative-versions").WithTags("Narrative: versions");
        nv.MapGet("/", (Guid projectId, NarrativeService s, CancellationToken ct) => s.ListVersionsAsync(projectId, ct));
        nv.MapPost("/", async (Guid projectId, CreateNarrativeVersionRequest r, NarrativeService s, CancellationToken ct) => Results.Created("", await s.CreateVersionAsync(projectId, r, ct)));
        nv.MapGet("/compare", (Guid projectId, Guid a, Guid b, NarrativeService s, CancellationToken ct) => s.CompareAsync(projectId, a, b, ct));
        nv.MapGet("/{versionId:guid}", (Guid projectId, Guid versionId, NarrativeService s, CancellationToken ct) => s.GetVersionAsync(projectId, versionId, ct));
        nv.MapPatch("/{versionId:guid}", (Guid projectId, Guid versionId, UpdateNarrativeVersionRequest r, NarrativeService s, CancellationToken ct) => s.UpdateVersionAsync(projectId, versionId, r, ct));
        nv.MapPost("/{versionId:guid}/branch", async (Guid projectId, Guid versionId, BranchRequest r, NarrativeService s, CancellationToken ct) => Results.Created("", await s.BranchAsync(projectId, versionId, r, ct)));
        nv.MapPost("/{versionId:guid}/items", async (Guid projectId, Guid versionId, AddItemRequest r, HttpRequest http, NarrativeService s, CancellationToken ct) =>
            Results.Created("", await s.AddItemAsync(projectId, versionId, r with { IdempotencyKey = r.IdempotencyKey ?? Header(http, IdempotencyHeader) }, ct)));
        nv.MapPatch("/{versionId:guid}/items/{itemId:guid}", (Guid projectId, Guid versionId, Guid itemId, UpdateItemRequest r, NarrativeService s, CancellationToken ct) =>
            s.UpdateItemAsync(projectId, versionId, itemId, r, ct));
        nv.MapDelete("/{versionId:guid}/items/{itemId:guid}", async (Guid projectId, Guid versionId, Guid itemId, NarrativeService s, CancellationToken ct) =>
        {
            await s.RemoveItemAsync(projectId, versionId, itemId, ct);
            return Results.NoContent();
        });
        nv.MapPost("/{versionId:guid}/rebalance", (Guid projectId, Guid versionId, NarrativeService s, CancellationToken ct) => s.RebalanceAsync(projectId, versionId, ct));

        // ---------- Task-oriented actions (spec §24) ----------
        var actions = p.MapGroup("/actions").WithTags("Actions");
        actions.MapPost("/reorder-narrative", (Guid projectId, ReorderNarrativeCommand c, HttpRequest http, NarrativeService s, CancellationToken ct) =>
            s.ReorderAsync(projectId, c.VersionId, new ReorderRequest(c.ItemId, c.AfterItemId, c.ExpectedVersion, c.IdempotencyKey ?? Header(http, IdempotencyHeader)), ct));
        actions.MapPost("/preview-revision-impact", (Guid projectId, PreviewRevisionImpactCommand c, ImpactService s, CancellationToken ct) =>
            s.PreviewRevisionAsync(projectId, c.RevisionId, c.MaxDepth, ct));
        actions.MapPost("/preview-scene-change", (Guid projectId, SceneChangePreviewRequest r, ImpactService s, CancellationToken ct) =>
            s.PreviewSceneChangeAsync(projectId, r, ct));
        actions.MapPost("/preview-object-change", (Guid projectId, ObjectChangePreviewRequest r, ImpactService s, CancellationToken ct) =>
            s.PreviewObjectChangeAsync(projectId, r, ct));

        // ---------- Canvas ----------
        p.MapGet("/canvas", (Guid projectId, bool? personal, CanvasService s, CancellationToken ct) => s.GetAsync(projectId, personal ?? false, ct)).WithTags("Narrative: canvas");
        p.MapPut("/canvas", (Guid projectId, bool? personal, SaveCanvasRequest r, CanvasService s, CancellationToken ct) => s.SaveAsync(projectId, personal ?? false, r, ct)).WithTags("Narrative: canvas");

        // ---------- Screenplay interchange ----------
        var ix = p.MapGroup("").WithTags("Integrations");
        ix.MapPost("/screenplay-imports", async (Guid projectId, HttpRequest http, FountainImportService s, CancellationToken ct) =>
        {
            if (!http.HasFormContentType)
                throw new BadHttpRequestException("Send multipart/form-data with a 'file' field, or POST JSON to /screenplay-imports/text.");
            var form = await http.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? throw new BadHttpRequestException("Missing 'file'.");
            if (file.Length > 5 * 1024 * 1024) throw new DomainValidationException("file_too_large", "Fountain files are limited to 5 MB.");
            byte[] bytes;
            using (var ms = new MemoryStream()) { await file.CopyToAsync(ms, ct); bytes = ms.ToArray(); }
            string? manifest = null;
            if (form.Files.GetFile("manifest") is { } mf)
            {
                if (mf.Length > 2 * 1024 * 1024) throw new DomainValidationException("manifest_too_large", "Manifest is limited to 2 MB.");
                using var reader = new StreamReader(mf.OpenReadStream());
                manifest = await reader.ReadToEndAsync(ct);
            }
            else if (form.TryGetValue("manifest", out var mtext)) manifest = mtext.ToString();
            var create = !form.TryGetValue("createNarrativeVersion", out var cnv) || !bool.TryParse(cnv, out var b) || b;
            var result = await s.ImportAsync(projectId, file.FileName, bytes, manifest,
                new ImportOptions(create, form.TryGetValue("narrativeVersionLabel", out var lbl) ? lbl.ToString() : null, Header(http, IdempotencyHeader)), ct);
            return Results.Ok(result);
        }).DisableAntiforgery();
        ix.MapPost("/screenplay-imports/text", (Guid projectId, JsonImportRequest r, HttpRequest http, FountainImportService s, CancellationToken ct) =>
            s.ImportAsync(projectId, r.FileName ?? "pasted.fountain", System.Text.Encoding.UTF8.GetBytes(r.Content ?? ""), r.Manifest,
                new ImportOptions(r.CreateNarrativeVersion ?? true, r.NarrativeVersionLabel, r.IdempotencyKey ?? Header(http, IdempotencyHeader)), ct));
        ix.MapGet("/import-runs", (Guid projectId, FountainImportService s, CancellationToken ct) => s.ListRunsAsync(projectId, ct));
        ix.MapGet("/import-runs/{runId:guid}", (Guid projectId, Guid runId, FountainImportService s, CancellationToken ct) => s.GetRunAsync(projectId, runId, ct));
        ix.MapPost("/exports/fountain/preview", (Guid projectId, FountainExportRequest r, ExportService s, CancellationToken ct) => s.PreviewAsync(projectId, r, ct));
        ix.MapPost("/exports/fountain", (Guid projectId, FountainExportRequest r, ExportService s, CancellationToken ct) => s.ExportAsync(projectId, r, ct));
        ix.MapGet("/export", (Guid projectId, ProjectExportService s, CancellationToken ct) => s.ExportAsync(projectId, ct));
        ix.MapGet("/reconciliation-cases", (Guid projectId, ReconciliationStatus? status, ReconciliationService s, CancellationToken ct) => s.ListAsync(projectId, status, ct));
        ix.MapPost("/reconciliation-cases/{caseId:guid}/resolve", (Guid projectId, Guid caseId, ResolveCaseRequest r, ReconciliationService s, CancellationToken ct) =>
            s.ResolveAsync(projectId, caseId, r, ct));
        ix.MapGet("/screenplay-revisions", async (Guid projectId, IProjectAuthorizer access, FilmOsDbContext db, CancellationToken ct) =>
        {
            await access.ReadAsync(projectId, ct);
            return await db.ScreenplayRevisions.AsNoTracking().Where(r => r.ProjectId == projectId).OrderByDescending(r => r.CreatedAt)
                .Select(r => new ScreenplayRevisionDto(r.Id, r.Label, r.Origin.ToString(), r.SceneCount, r.ParentId, r.Checksum, r.CreatedAt)).ToListAsync(ct);
        });
        ix.MapGet("/screenplay-revisions/{revisionId:guid}", (Guid projectId, Guid revisionId, FilmOS.Application.Production.ScriptService s, CancellationToken ct) =>
            s.GetRevisionAsync(projectId, revisionId, ct));
        ix.MapGet("/connections", (Guid projectId, ExplorerService s, CancellationToken ct) => s.ConnectionsAsync(projectId, ct));

        // ---------- Ontology explorer (minimal Master Ontology Studio) ----------
        var ox = p.MapGroup("").WithTags("Ontology: explorer");
        ox.MapGet("/overview", (Guid projectId, ExplorerService s, CancellationToken ct) => s.OverviewAsync(projectId, ct));
        ox.MapGet("/objects", (Guid projectId, string? q, ObjectType? type, int? limit, ExplorerService s, CancellationToken ct) => s.SearchAsync(projectId, q, type, limit ?? 100, ct));
        ox.MapGet("/objects/{id:guid}", (Guid projectId, Guid id, ExplorerService s, CancellationToken ct) => s.GetAsync(projectId, id, ct));
        ox.MapGet("/objects/{id:guid}/provenance", (Guid projectId, Guid id, ReconciliationService s, CancellationToken ct) => s.ProvenanceAsync(projectId, id, ct));
        ox.MapGet("/graph", (Guid projectId, Guid root, int? depth, int? maxNodes, ExplorerService s, CancellationToken ct) =>
            s.GraphAsync(projectId, root, depth ?? 2, maxNodes ?? 200, ct));
        ox.MapGet("/audit", (Guid projectId, Guid? objectId, int? limit, string? action, string? objectType, Guid? actorId, ExplorerService s, CancellationToken ct) =>
            s.AuditAsync(projectId, objectId, limit ?? 100, ct, action, objectType, actorId));

        p.MapProductionEndpoints();
    }

    private static string? Header(HttpRequest http, string name) =>
        http.Headers.TryGetValue(name, out var v) && !string.IsNullOrWhiteSpace(v) ? v.ToString() : null;
}
