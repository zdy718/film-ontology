using System.Security.Cryptography;
using System.Text;
using FilmOS.Application.Common;
using FilmOS.Application.Narrative;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Integrations.Fountain;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Relations;
using FilmOS.Production;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Production;

public sealed record ScriptDraftDto(Guid Id, Guid AuthorId, string? AuthorName, string Visibility, string Title, IReadOnlyDictionary<string, string> TitlePage,
    Guid? BaseRevisionId, IReadOnlyList<DraftScene> Scenes, long Version, DateTimeOffset UpdatedAt, bool IsMine, int PageEighths);

public sealed record SaveDraftRequest(string? Title, Dictionary<string, string>? TitlePage, List<DraftScene>? Scenes, Visibility? Visibility, long? ExpectedVersion);

public sealed record PublishDraftRequest(string? Label, long? ExpectedVersion);

public sealed record ScriptChange(Guid SceneId, string Heading, string Change, int? OldOrdinal, int? NewOrdinal);

public sealed record PublishResult(Guid RevisionId, string Label, IReadOnlyList<ScriptChange> Changes, ScriptDraftDto Draft);

public sealed record ResetDraftRequest(Guid? RevisionId, long? ExpectedVersion);

public sealed record RevisionSceneDto(Guid SceneId, int Ordinal, string Heading, IReadOnlyList<ScriptBlock> Blocks, IReadOnlyList<string> Characters, string Fingerprint, int PageEighths);

public sealed record ScreenplayRevisionDetailDto(Guid Id, string Label, string Origin, int SceneCount, Guid? ParentId, string Checksum,
    IReadOnlyDictionary<string, string> TitlePage, DateTimeOffset CreatedAt, IReadOnlyList<RevisionSceneDto> Scenes);

/// <summary>
/// Screenwriter (spec §10): typed blocks, continuous draft save, explicit publication of immutable revisions.
/// Scene identity is the draft scene's UUID: headings and numbers stay labels.
/// </summary>
public sealed class ScriptService(OntologyWriter w, ProjectAccess access, RequestContext ctx, RelationService relations)
{
    private static readonly HashSet<string> BlockTypes =
        ["action", "character", "dialogue", "parenthetical", "transition", "centered", "section", "synopsis", "note", "page_break", "lyric"];

    private FilmOsDbContext Db => w.Db;

    public async Task<ScriptDraftDto> MineAsync(Guid projectId, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var user = ctx.RequireUser();
        var draft = await Db.ScriptDrafts.FirstOrDefaultAsync(d => d.ProjectId == projectId && d.AuthorId == user, ct);
        if (draft is null)
        {
            var project = await Db.Projects.AsNoTracking().FirstAsync(p => p.Id == projectId, ct);
            draft = new ScriptDraft { ProjectId = projectId, AuthorId = user, Title = project.Title };
            await LoadFromRevisionAsync(draft, null, ct);
            Db.ScriptDrafts.Add(draft);
            w.Audit(projectId, "script.draft_created", null, null, new { draftId = draft.Id });
            await w.SaveAsync(ct);
        }
        return await ToDtoAsync(draft, ct);
    }

    public async Task<IReadOnlyList<ScriptDraftDto>> ListAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var user = ctx.RequireUser();
        var drafts = await Db.ScriptDrafts.AsNoTracking()
            .Where(d => d.ProjectId == projectId && (d.Visibility == Visibility.Project || d.AuthorId == user))
            .OrderByDescending(d => d.UpdatedAt).ToListAsync(ct);
        var result = new List<ScriptDraftDto>();
        foreach (var d in drafts) result.Add(await ToDtoAsync(d, ct));
        return result;
    }

    public async Task<ScriptDraftDto> GetAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        return await ToDtoAsync(await VisibleAsync(projectId, id, ct), ct);
    }

    public async Task<ScriptDraftDto> SaveAsync(Guid projectId, Guid id, SaveDraftRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var draft = await OwnAsync(projectId, id, ct);
        Guard.ExpectVersion("Script draft", req.ExpectedVersion, draft.Version);
        if (req.Title is not null) draft.Title = Guard.Required(req.Title, "title", 300);
        if (req.TitlePage is not null) draft.TitlePage = req.TitlePage.Where(kv => kv.Key.Length is > 0 and <= 64).Take(30)
            .ToDictionary(kv => kv.Key.Trim(), kv => kv.Value.Length > 2000 ? kv.Value[..2000] : kv.Value);
        if (req.Scenes is not null) draft.Scenes = Validate(req.Scenes);
        if (req.Visibility is not null) draft.Visibility = req.Visibility.Value;
        // Draft content is personal working text; the audit records the fact of a save, never the text.
        await w.SaveAsync(ct);
        return await ToDtoAsync(draft, ct);
    }

    public async Task<ScriptDraftDto> ResetAsync(Guid projectId, Guid id, ResetDraftRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var draft = await OwnAsync(projectId, id, ct);
        Guard.ExpectVersion("Script draft", req.ExpectedVersion, draft.Version);
        await LoadFromRevisionAsync(draft, req.RevisionId, ct);
        w.Audit(projectId, "script.draft_reset", null, null, new { draftId = id, req.RevisionId });
        await w.SaveAsync(ct);
        return await ToDtoAsync(draft, ct);
    }

    public async Task<string> FountainAsync(Guid projectId, Guid id, bool markers, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var draft = await VisibleAsync(projectId, id, ct);
        return Write(draft, markers);
    }

    public async Task<ScreenplayRevisionDetailDto> GetRevisionAsync(Guid projectId, Guid revisionId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var rev = await Db.ScreenplayRevisions.AsNoTracking().FirstOrDefaultAsync(r => r.ProjectId == projectId && r.Id == revisionId, ct)
                  ?? throw new NotFoundException("Screenplay revision", revisionId);
        var scenes = await Db.SceneRevisions.AsNoTracking()
            .Where(r => r.ScreenplayRevisionId == revisionId)
            .OrderBy(r => r.Ordinal)
            .ToListAsync(ct);
        var sceneDtos = scenes.Select(s => new RevisionSceneDto(s.SceneId, s.Ordinal, s.Heading, s.Blocks, s.Characters, s.Fingerprint, ScriptMetrics.PageEighths(s.Blocks))).ToList();
        return new ScreenplayRevisionDetailDto(rev.Id, rev.Label, rev.Origin.ToString(), rev.SceneCount, rev.ParentId, rev.Checksum, rev.TitlePage, rev.CreatedAt, sceneDtos);
    }

    /// <summary>Publish a named immutable revision plus a change summary: new, modified, moved, unchanged and retired scenes.</summary>
    public async Task<PublishResult> PublishAsync(Guid projectId, Guid id, PublishDraftRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var user = ctx.RequireUser();
        var draft = await OwnAsync(projectId, id, ct);
        Guard.ExpectVersion("Script draft", req.ExpectedVersion, draft.Version);
        if (draft.Scenes.Count == 0) throw new DomainValidationException("empty_draft", "A draft needs at least one scene before it can be published.");

        var sceneIds = draft.Scenes.Select(s => s.SceneId).ToList();
        var foreign = await Db.OntologyObjects.AsNoTracking().AnyAsync(o => sceneIds.Contains(o.Id) && (o.ProjectId != projectId || o.ObjectType != ObjectType.Scene), ct);
        if (foreign) throw new DomainValidationException("invalid_scene_id", "A draft scene ID belongs to another object or project.");

        var prev = await Db.ScreenplayRevisions.AsNoTracking().Where(r => r.ProjectId == projectId).OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(ct);
        var prevScenes = prev is null ? [] : await Db.SceneRevisions.AsNoTracking().Where(r => r.ScreenplayRevisionId == prev.Id).OrderBy(r => r.Ordinal).ToListAsync(ct);
        var prevBySceneId = prevScenes.GroupBy(p => p.SceneId).ToDictionary(g => g.Key, g => g.First());
        var existing = await Db.Scenes.Where(s => s.ProjectId == projectId && sceneIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var revCount = await Db.ScreenplayRevisions.CountAsync(r => r.ProjectId == projectId, ct);

        var text = Write(draft, markers: false);
        var rev = w.Register(new ScreenplayRevision
        {
            ProjectId = projectId,
            ParentId = prev?.Id,
            Origin = RevisionOrigin.Native,
            Label = string.IsNullOrWhiteSpace(req.Label) ? $"Draft {revCount + 1} · {w.Now:yyyy-MM-dd}" : Guard.Required(req.Label, "label", 200),
            Checksum = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text))),
            TitlePage = draft.TitlePage,
            SceneCount = draft.Scenes.Count,
            CreatedBy = user,
        });

        var characterMap = await EnsureCharactersAsync(projectId, draft.Scenes.SelectMany(CharactersOf).Distinct().ToList(), ct);
        var features = (await Db.Relations.AsNoTracking()
            .Where(r => r.ProjectId == projectId && r.Type == RelationTypes.Features && (r.Status == RelationStatus.Asserted || r.Status == RelationStatus.Proposed))
            .Select(r => new { r.SourceId, r.TargetId }).ToListAsync(ct)).Select(x => (x.SourceId, x.TargetId)).ToHashSet();

        // Moves are judged on the relative order of scenes present in both revisions, so inserts do not mark everything "moved".
        var survivingPrev = prevScenes.Where(p => sceneIds.Contains(p.SceneId)).Select(p => p.SceneId).Distinct().ToList();
        var survivingNow = sceneIds.Where(prevBySceneId.ContainsKey).ToList();

        var changes = new List<ScriptChange>();
        for (var i = 0; i < draft.Scenes.Count; i++)
        {
            var ds = draft.Scenes[i];
            var fp = SceneExtractor.Fingerprint(ds.Heading, ds.Blocks.Select(b => (b.Type, b.Text)));
            var chars = CharactersOf(ds).ToList();
            var parsed = SceneExtractor.ParseHeading(ds.Heading);
            if (!existing.TryGetValue(ds.SceneId, out var scene))
            {
                scene = w.Register(new Scene { Id = ds.SceneId, ProjectId = projectId, Title = TitleFor(parsed, ds.Heading), Status = SceneStatus.Draft });
                existing[scene.Id] = scene;
                w.Emit("SceneCreated", projectId, scene.Id, scene.Version, new { origin = "screenwriter" });
            }
            else if (scene.Status is SceneStatus.Retired or SceneStatus.Provisional)
            {
                if (scene.Status == SceneStatus.Retired) await w.SetRetiredAsync(projectId, scene.Id, false, ct);
                scene.Status = SceneStatus.Draft;
            }
            var sr = new SceneRevision
            {
                ProjectId = projectId, SceneId = scene.Id, ScreenplayRevisionId = rev.Id, Ordinal = i + 1, Heading = ds.Heading.Trim(),
                Blocks = ds.Blocks, Fingerprint = fp, Characters = chars, CreatedAt = w.Now,
            };
            Db.SceneRevisions.Add(sr);
            scene.Heading = sr.Heading;
            scene.Setting = parsed.Setting;
            scene.LocationName = parsed.Location;
            scene.TimeOfDay = parsed.TimeOfDay;
            scene.SceneNumber = (i + 1).ToString();
            scene.ContentFingerprint = fp;
            scene.LatestRevisionId = rev.Id; // screenplay revision id, same convention as Fountain import
            if (!string.IsNullOrWhiteSpace(ds.Synopsis)) scene.Summary = ds.Synopsis;
            scene.EstimatedDurationSeconds ??= ScriptMetrics.EstimatedSeconds(ScriptMetrics.PageEighths(ds.Blocks));
            foreach (var name in chars)
                if (characterMap.TryGetValue(name, out var cid) && features.Add((scene.Id, cid)))
                    relations.Stage(projectId, RelationTypes.Features, scene.Id, ObjectType.Scene, cid, ObjectType.Character, RelationStrength.Strict, Origin.User, null);

            string change;
            if (!prevBySceneId.TryGetValue(ds.SceneId, out var before)) change = "new";
            else
            {
                var modified = before.Fingerprint != fp;
                var moved = survivingPrev.IndexOf(ds.SceneId) != survivingNow.IndexOf(ds.SceneId);
                change = modified && moved ? "modified_and_moved" : modified ? "modified" : moved ? "moved" : "unchanged";
            }
            changes.Add(new ScriptChange(ds.SceneId, sr.Heading, change, before?.Ordinal, i + 1));
        }

        // A scene removed from the script is retired, never deleted: production records may still point at it (spec §10).
        foreach (var gone in prevScenes.Where(p => !sceneIds.Contains(p.SceneId)).GroupBy(p => p.SceneId).Select(g => g.First()))
        {
            var scene = await Db.Scenes.FirstOrDefaultAsync(s => s.Id == gone.SceneId, ct);
            if (scene is not null && scene.Status != SceneStatus.Retired)
            {
                scene.Status = SceneStatus.Retired;
                await w.SetRetiredAsync(projectId, scene.Id, true, ct);
            }
            changes.Add(new ScriptChange(gone.SceneId, gone.Heading, "retired", gone.Ordinal, null));
        }
        if (prev is not null)
            relations.Stage(projectId, RelationTypes.Supersedes, rev.Id, ObjectType.ScreenplayRevision, prev.Id, ObjectType.ScreenplayRevision, RelationStrength.Strict, Origin.User, null);

        draft.BaseRevisionId = rev.Id;
        var summary = changes.GroupBy(c => c.Change).ToDictionary(g => g.Key, g => g.Count());
        w.Audit(projectId, "script.published", rev.Id, ObjectType.ScreenplayRevision, new { rev.Label, summary });
        w.Emit("ScreenplayRevisionPublished", projectId, rev.Id, rev.Version, new { summary, sceneCount = rev.SceneCount });
        await w.SaveAsync(ct);
        return new PublishResult(rev.Id, rev.Label, changes, await ToDtoAsync(draft, ct));
    }

    // ---------- helpers ----------
    private async Task LoadFromRevisionAsync(ScriptDraft draft, Guid? revisionId, CancellationToken ct)
    {
        var rev = revisionId is { } rid
            ? await Db.ScreenplayRevisions.AsNoTracking().FirstOrDefaultAsync(r => r.ProjectId == draft.ProjectId && r.Id == rid, ct) ?? throw new NotFoundException("Screenplay revision", rid)
            : await Db.ScreenplayRevisions.AsNoTracking().Where(r => r.ProjectId == draft.ProjectId).OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(ct);
        if (rev is null) { draft.Scenes = []; draft.BaseRevisionId = null; return; }
        var scenes = await Db.SceneRevisions.AsNoTracking().Where(r => r.ScreenplayRevisionId == rev.Id).OrderBy(r => r.Ordinal).ToListAsync(ct);
        var ids = scenes.Select(s => s.SceneId).ToList();
        var summaries = await Db.Scenes.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.Summary, ct);
        // A scene repeated in a source script is kept once in the draft: repeats are narrative occurrences, not script scenes.
        draft.Scenes = scenes.DistinctBy(s => s.SceneId)
            .Select(s => new DraftScene(s.SceneId, s.Heading, s.Blocks.ToList(), summaries.GetValueOrDefault(s.SceneId))).ToList();
        draft.TitlePage = rev.TitlePage.Count > 0 ? new Dictionary<string, string>(rev.TitlePage) : draft.TitlePage;
        draft.BaseRevisionId = rev.Id;
    }

    private static List<DraftScene> Validate(List<DraftScene> scenes)
    {
        if (scenes.Count > 2000) throw new DomainValidationException("too_many_scenes", "A draft is limited to 2,000 scenes.");
        if (scenes.Select(s => s.SceneId).Distinct().Count() != scenes.Count)
            throw new DomainValidationException("duplicate_scene", "Each scene may appear once in a draft. Use narrative versions for repeated occurrences.");
        var totalBlocks = 0;
        var result = new List<DraftScene>(scenes.Count);
        foreach (var s in scenes)
        {
            if (s.SceneId == Guid.Empty) throw new DomainValidationException("invalid_scene_id", "Scene IDs must be non-empty UUIDs.");
            var heading = Guard.Required(s.Heading, "heading", 500);
            var blocks = s.Blocks ?? [];
            totalBlocks += blocks.Count;
            foreach (var b in blocks)
            {
                if (!BlockTypes.Contains(b.Type)) throw new DomainValidationException("invalid_block_type", $"Unsupported block type '{b.Type}'.").With("allowed", BlockTypes.ToArray());
                if (b.Text.Length > 10_000) throw new DomainValidationException("block_too_long", "A block is limited to 10,000 characters.");
            }
            result.Add(new DraftScene(s.SceneId, heading, blocks, Guard.Optional(s.Synopsis, "synopsis", 2000)));
        }
        if (totalBlocks > 50_000) throw new DomainValidationException("draft_too_large", "A draft is limited to 50,000 blocks.");
        return result;
    }

    private static IEnumerable<string> CharactersOf(DraftScene s) =>
        s.Blocks.Where(b => b.Type == "character").Select(b => SceneExtractor.CharacterName(b.Text)).Where(n => n.Length > 0).Distinct();

    private static string TitleFor(ParsedHeading parsed, string heading)
    {
        var loc = parsed.Location ?? heading.Trim();
        return parsed.TimeOfDay is null ? loc : $"{loc} ({parsed.TimeOfDay.ToLowerInvariant()})";
    }

    private async Task<Dictionary<string, Guid>> EnsureCharactersAsync(Guid projectId, List<string> names, CancellationToken ct)
    {
        var existing = await Db.Characters.Where(c => c.ProjectId == projectId).ToListAsync(ct);
        var map = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in existing)
        {
            map.TryAdd(c.Name.ToUpperInvariant(), c.Id);
            foreach (var a in c.Aliases) map.TryAdd(a.ToUpperInvariant(), c.Id);
        }
        foreach (var name in names.Where(n => !map.ContainsKey(n)))
        {
            var display = string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Length <= 1 ? p : char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));
            var c = w.Register(new Character { ProjectId = projectId, Name = display });
            map[name] = c.Id;
            w.Emit("CharacterCreated", projectId, c.Id, c.Version, new { origin = "screenwriter" });
        }
        return map;
    }

    private static string Write(ScriptDraft draft, bool markers)
    {
        var tp = draft.TitlePage.Count > 0 ? draft.TitlePage.ToList() : [new("Title", draft.Title)];
        var scenes = draft.Scenes.Select(s => new ExportScene(s.SceneId, s.Heading, null,
            s.Blocks.Select(b => new ExportBlock(b.Type, b.Text, b.Dual)).ToList())).ToList();
        return FountainWriter.Write(tp, scenes, new ExportOptions(IncludeIdMarkers: markers));
    }

    private async Task<ScriptDraft> VisibleAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        var user = ctx.RequireUser();
        return await Db.ScriptDrafts.FirstOrDefaultAsync(d => d.ProjectId == projectId && d.Id == id && (d.Visibility == Visibility.Project || d.AuthorId == user), ct)
               ?? throw new NotFoundException("Script draft", id);
    }

    private async Task<ScriptDraft> OwnAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        var draft = await VisibleAsync(projectId, id, ct);
        if (draft.AuthorId != ctx.RequireUser()) throw new ForbiddenException("Only the author can change this draft.");
        return draft;
    }

    private async Task<ScriptDraftDto> ToDtoAsync(ScriptDraft d, CancellationToken ct)
    {
        var name = await Db.Users.AsNoTracking().Where(u => u.Id == d.AuthorId).Select(u => u.DisplayName).FirstOrDefaultAsync(ct);
        return new ScriptDraftDto(d.Id, d.AuthorId, name, d.Visibility.ToString(), d.Title, d.TitlePage, d.BaseRevisionId, d.Scenes, d.Version, d.UpdatedAt,
            d.AuthorId == ctx.UserId, d.Scenes.Sum(s => ScriptMetrics.PageEighths(s.Blocks)));
    }
}
