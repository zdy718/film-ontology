using FilmOS.Application.Common;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Model;
using FilmOS.Ontology.Ordering;
using FilmOS.Ontology.Relations;
using FilmOS.Ontology.Temporal;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Narrative;

// ---------- DTOs ----------
public sealed record IdeaDto(Guid Id, string Title, string? Body, string? KindSuggestion, string Status, string Visibility,
    string Certainty, string? Color, IReadOnlyList<string> Tags, Guid AuthorId, string? SourceQuote, long Version,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, int PlacementCount);

public sealed record CreateIdeaRequest(string Title, string? Body, string? KindSuggestion, Visibility? Visibility,
    Certainty? Certainty, string? Color, List<string>? Tags, string? SourceQuote);

public sealed record UpdateIdeaRequest(string? Title, string? Body, string? KindSuggestion, Visibility? Visibility,
    Certainty? Certainty, string? Color, List<string>? Tags, IdeaStatus? Status, long? ExpectedVersion);

public sealed record PromoteIdeaRequest(ObjectType TargetType, string? Title, long? ExpectedVersion);

public sealed record PromoteIdeaResult(IdeaDto Idea, Guid TargetId, ObjectType TargetType, Guid RelationId);

public sealed record StoryEventDto(Guid Id, string Title, string? Description, string? EarliestLabel, string? LatestLabel,
    DateTimeOffset? Earliest, DateTimeOffset? Latest, string Precision, Guid? RelativeAnchorEventId, string Certainty,
    string? ChronologyKey, string Status, string? Color, long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record CreateStoryEventRequest(string Title, string? Description, string? EarliestLabel, string? LatestLabel,
    DateTimeOffset? Earliest, DateTimeOffset? Latest, TimePrecision? Precision, Certainty? Certainty, string? Color, Guid? AfterEventId);

public sealed record UpdateStoryEventRequest(string? Title, string? Description, string? EarliestLabel, string? LatestLabel,
    DateTimeOffset? Earliest, DateTimeOffset? Latest, TimePrecision? Precision, Guid? RelativeAnchorEventId, Certainty? Certainty,
    LifecycleStatus? Status, string? Color, bool ClearEarliest = false, bool ClearLatest = false, long? ExpectedVersion = null);

public sealed record MoveEventRequest(Guid? AfterEventId, Guid? BeforeEventId, long? ExpectedVersion);

public sealed record SceneDto(Guid Id, string Title, string? Summary, string? Heading, string? Setting, string? LocationName,
    string? TimeOfDay, string? SceneNumber, string Status, Guid? LatestRevisionId, string? ContentFingerprint,
    int? EstimatedDurationSeconds, string? Color, long Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public sealed record SceneDetailDto(SceneDto Scene, IReadOnlyList<ScriptBlock> Blocks, IReadOnlyList<string> Characters, int RevisionCount);

public sealed record CreateSceneRequest(string Title, string? Summary, string? Heading, int? EstimatedDurationSeconds, string? Color);

public sealed record UpdateSceneRequest(string? Title, string? Summary, string? Heading, int? EstimatedDurationSeconds,
    string? Color, SceneStatus? Status, long? ExpectedVersion);

public sealed record CharacterDto(Guid Id, string Name, IReadOnlyList<string> Aliases, string? Description, string? Motivation,
    string? Arc, string Status, long Version);

public sealed record UpsertCharacterRequest(string? Name, List<string>? Aliases, string? Description, string? Motivation, string? Arc, long? ExpectedVersion);

public sealed record SequenceDto(Guid Id, string Title, string? Description, Guid? ParentId, string? Color, long Version);

public sealed record UpsertSequenceRequest(string? Title, string? Description, Guid? ParentId, string? Color, long? ExpectedVersion);

public static class Mapping
{
    public static IdeaDto ToDto(this Idea i, int placements = 0) => new(i.Id, i.Title, i.Body, i.KindSuggestion, i.Status.ToString(),
        i.Visibility.ToString(), i.Certainty.ToString(), i.Color, i.Tags, i.AuthorId, i.SourceQuote, i.Version, i.CreatedAt, i.UpdatedAt, placements);

    public static StoryEventDto ToDto(this StoryEvent e) => new(e.Id, e.Title, e.Description, e.EarliestLabel, e.LatestLabel,
        e.Earliest, e.Latest, e.Precision.ToString(), e.RelativeAnchorEventId, e.Certainty.ToString(), e.ChronologyKey,
        e.Status.ToString(), e.Color, e.Version, e.CreatedAt, e.UpdatedAt);

    public static SceneDto ToDto(this Scene s) => new(s.Id, s.Title, s.Summary, s.Heading, s.Setting, s.LocationName, s.TimeOfDay,
        s.SceneNumber, s.Status.ToString(), s.LatestRevisionId, s.ContentFingerprint, s.EstimatedDurationSeconds, s.Color,
        s.Version, s.CreatedAt, s.UpdatedAt);

    public static CharacterDto ToDto(this Character c) => new(c.Id, c.Name, c.Aliases, c.Description, c.Motivation, c.Arc, c.Status.ToString(), c.Version);

    public static SequenceDto ToDto(this Sequence s) => new(s.Id, s.Title, s.Description, s.ParentId, s.Color, s.Version);
}

// ---------- Ideas ----------
public sealed class IdeaService(OntologyWriter w, ProjectAccess access, RequestContext ctx, RelationService relations)
{
    private FilmOsDbContext Db => w.Db;

    /// <summary>Private ideas are visible only to their author (INT-06).</summary>
    private IQueryable<Idea> Visible(Guid projectId)
    {
        var user = ctx.RequireUser();
        return Db.Ideas.Where(i => i.ProjectId == projectId && (i.Visibility == Visibility.Project || i.AuthorId == user));
    }

    public async Task<IdeaDto> CreateAsync(Guid projectId, CreateIdeaRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var idea = w.Register(new Idea
        {
            ProjectId = projectId,
            Title = Guard.Required(req.Title, "title", 500),
            Body = Guard.Optional(req.Body, "body"),
            KindSuggestion = req.KindSuggestion?.Trim().ToLowerInvariant(),
            Visibility = req.Visibility ?? Visibility.Project,
            Certainty = req.Certainty ?? Certainty.Known,
            Color = req.Color,
            Tags = (req.Tags ?? []).Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().Take(20).ToList(),
            AuthorId = ctx.RequireUser(),
            SourceQuote = Guard.Optional(req.SourceQuote, "sourceQuote", 5000),
        });
        w.Audit(projectId, "idea.created", idea.Id, ObjectType.Idea);
        if (idea.Visibility == Visibility.Project)
            w.Emit("IdeaCaptured", projectId, idea.Id, idea.Version);
        await w.SaveAsync(ct);
        return idea.ToDto();
    }

    public async Task<IReadOnlyList<IdeaDto>> ListAsync(Guid projectId, IdeaStatus? status, bool unplacedOnly, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Visible(projectId).AsNoTracking();
        if (status is { } s) q = q.Where(i => i.Status == s);
        var ideas = await q.OrderByDescending(i => i.CreatedAt).ToListAsync(ct);
        var ids = ideas.Select(i => i.Id).ToList();
        var placements = await Db.NarrativeItems.AsNoTracking()
            .Where(n => n.IdeaId != null && ids.Contains(n.IdeaId!.Value))
            .GroupBy(n => n.IdeaId!.Value).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var result = ideas.Select(i => i.ToDto(placements.GetValueOrDefault(i.Id))).ToList();
        return unplacedOnly ? result.Where(r => r.PlacementCount == 0 && r.Status == nameof(IdeaStatus.Inbox)).ToList() : result;
    }

    public async Task<IdeaDto> GetAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var idea = await Visible(projectId).AsNoTracking().FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Idea", id);
        return idea.ToDto();
    }

    public async Task<IdeaDto> UpdateAsync(Guid projectId, Guid id, UpdateIdeaRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var idea = await Visible(projectId).FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Idea", id);
        Guard.ExpectVersion("Idea", req.ExpectedVersion, idea.Version);
        if (req.Visibility is { } vis && vis != idea.Visibility && idea.AuthorId != ctx.RequireUser())
            throw new ForbiddenException("Only the author can change an idea's visibility.");
        if (req.Title is not null) idea.Title = Guard.Required(req.Title, "title", 500);
        if (req.Body is not null) idea.Body = Guard.Optional(req.Body, "body");
        if (req.KindSuggestion is not null) idea.KindSuggestion = req.KindSuggestion.Trim().ToLowerInvariant();
        if (req.Visibility is not null) idea.Visibility = req.Visibility.Value;
        if (req.Certainty is not null) idea.Certainty = req.Certainty.Value;
        if (req.Color is not null) idea.Color = req.Color;
        if (req.Tags is not null) idea.Tags = req.Tags.Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().Take(20).ToList();
        if (req.Status is not null) idea.Status = req.Status.Value;
        w.Audit(projectId, "idea.updated", id, ObjectType.Idea, changes: req with { Body = req.Body is null ? null : "[changed]" });
        await w.SaveAsync(ct);
        return idea.ToDto();
    }

    /// <summary>Progressive elaboration: idea → event, scene or character, linked by ELABORATES_TO (spec §2).</summary>
    public async Task<PromoteIdeaResult> PromoteAsync(Guid projectId, Guid id, PromoteIdeaRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var idea = await Visible(projectId).FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException("Idea", id);
        Guard.ExpectVersion("Idea", req.ExpectedVersion, idea.Version);
        var title = string.IsNullOrWhiteSpace(req.Title) ? idea.Title : req.Title.Trim();
        OntologyEntity target = req.TargetType switch
        {
            ObjectType.StoryEvent => w.Register(new StoryEvent { ProjectId = projectId, Title = title, Description = idea.Body, Certainty = idea.Certainty, Color = idea.Color }),
            ObjectType.Scene => w.Register(new Scene { ProjectId = projectId, Title = title, Summary = idea.Body, Color = idea.Color }),
            ObjectType.Character => w.Register(new Character { ProjectId = projectId, Name = title, Description = idea.Body }),
            ObjectType.Sequence => w.Register(new Sequence { ProjectId = projectId, Title = title, Description = idea.Body, Color = idea.Color }),
            _ => throw new DomainValidationException("unsupported_promotion", $"Ideas cannot be promoted to {req.TargetType}."),
        };
        if (target is StoryEvent ev) ev.ChronologyKey = await NextChronologyKeyAsync(projectId, ct);
        idea.Status = IdeaStatus.Promoted;
        // An idea promoted from a private note becomes shared: promotion is an explicit publication.
        idea.Visibility = Visibility.Project;
        var rel = relations.Stage(projectId, RelationTypes.ElaboratesTo, idea.Id, ObjectType.Idea, target.Id, target.ObjectType, RelationStrength.Strict, Origin.User, null);
        w.Audit(projectId, "idea.promoted", id, ObjectType.Idea, new { targetId = target.Id, targetType = target.ObjectType.ToString() });
        w.Emit("IdeaPromoted", projectId, id, idea.Version + 1, new { targetId = target.Id, targetType = target.ObjectType.ToString() });
        await w.SaveAsync(ct);
        return new PromoteIdeaResult(idea.ToDto(), target.Id, target.ObjectType, rel.Id);
    }

    private async Task<string> NextChronologyKeyAsync(Guid projectId, CancellationToken ct)
    {
        var last = await Db.StoryEvents.Where(e => e.ProjectId == projectId && e.ChronologyKey != null)
            .OrderByDescending(e => e.ChronologyKey).Select(e => e.ChronologyKey).FirstOrDefaultAsync(ct);
        return OrderKeys.Between(last, null);
    }
}

// ---------- Story events ----------
public sealed class StoryEventService(OntologyWriter w, ProjectAccess access)
{
    private FilmOsDbContext Db => w.Db;

    public async Task<StoryEventDto> CreateAsync(Guid projectId, CreateStoryEventRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        ValidateInterval(req.Earliest, req.Latest);
        var ev = new StoryEvent
        {
            ProjectId = projectId,
            Title = Guard.Required(req.Title, "title", 500),
            Description = Guard.Optional(req.Description, "description"),
            EarliestLabel = req.EarliestLabel,
            LatestLabel = req.LatestLabel,
            Earliest = req.Earliest,
            Latest = req.Latest,
            Precision = req.Precision ?? TimePrecision.Unknown,
            Certainty = req.Certainty ?? Certainty.Known,
            Color = req.Color,
        };
        ev.ChronologyKey = await KeyAfterAsync(projectId, req.AfterEventId, null, ct);
        w.Register(ev);
        w.Audit(projectId, "event.created", ev.Id, ObjectType.StoryEvent);
        w.Emit("StoryEventCreated", projectId, ev.Id, ev.Version);
        await w.SaveAsync(ct);
        return ev.ToDto();
    }

    public async Task<IReadOnlyList<StoryEventDto>> ListAsync(Guid projectId, bool includeRetired, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.StoryEvents.AsNoTracking().Where(e => e.ProjectId == projectId);
        if (!includeRetired) q = q.Where(e => e.Status != LifecycleStatus.Retired);
        return (await q.OrderBy(e => e.ChronologyKey).ThenBy(e => e.CreatedAt).ToListAsync(ct)).Select(e => e.ToDto()).ToList();
    }

    public async Task<StoryEventDto> UpdateAsync(Guid projectId, Guid id, UpdateStoryEventRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var ev = await Db.StoryEvents.FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Id == id, ct) ?? throw new NotFoundException("Story event", id);
        Guard.ExpectVersion("Story event", req.ExpectedVersion, ev.Version);
        if (req.Title is not null) ev.Title = Guard.Required(req.Title, "title", 500);
        if (req.Description is not null) ev.Description = Guard.Optional(req.Description, "description");
        if (req.EarliestLabel is not null) ev.EarliestLabel = req.EarliestLabel;
        if (req.LatestLabel is not null) ev.LatestLabel = req.LatestLabel;
        if (req.ClearEarliest) ev.Earliest = null; else if (req.Earliest is not null) ev.Earliest = req.Earliest;
        if (req.ClearLatest) ev.Latest = null; else if (req.Latest is not null) ev.Latest = req.Latest;
        ValidateInterval(ev.Earliest, ev.Latest);
        if (req.Precision is not null) ev.Precision = req.Precision.Value;
        if (req.RelativeAnchorEventId is { } anchor)
        {
            if (anchor == id) throw new DomainValidationException("self_anchor", "An event cannot be anchored to itself.");
            if (!await Db.StoryEvents.AnyAsync(e => e.ProjectId == projectId && e.Id == anchor, ct)) throw new NotFoundException("Anchor event", anchor);
            ev.RelativeAnchorEventId = anchor;
        }
        if (req.Certainty is not null) ev.Certainty = req.Certainty.Value;
        if (req.Color is not null) ev.Color = req.Color;
        if (req.Status is { } st)
        {
            ev.Status = st;
            await w.SetRetiredAsync(projectId, id, st == LifecycleStatus.Retired, ct);
        }
        w.Audit(projectId, "event.updated", id, ObjectType.StoryEvent, req);
        w.Emit("StoryEventChanged", projectId, id, ev.Version + 1);
        await w.SaveAsync(ct);
        return ev.ToDto();
    }

    /// <summary>Moves an event within the chronology *view*. PRECEDES edges remain the semantic truth.</summary>
    public async Task<StoryEventDto> MoveAsync(Guid projectId, Guid id, MoveEventRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var ev = await Db.StoryEvents.FirstOrDefaultAsync(e => e.ProjectId == projectId && e.Id == id, ct) ?? throw new NotFoundException("Story event", id);
        Guard.ExpectVersion("Story event", req.ExpectedVersion, ev.Version);
        if (req.AfterEventId == id || req.BeforeEventId == id)
            throw new DomainValidationException("invalid_move", "An event cannot be positioned relative to itself.");
        ev.ChronologyKey = req.BeforeEventId is { } beforeId && req.AfterEventId is null
            ? await KeyBeforeAsync(projectId, beforeId, id, ct)
            : await KeyAfterAsync(projectId, req.AfterEventId, id, ct);
        w.Audit(projectId, "event.moved", id, ObjectType.StoryEvent, req);
        await w.SaveAsync(ct);
        return ev.ToDto();
    }

    private async Task<string> KeyBeforeAsync(Guid projectId, Guid beforeId, Guid? excluding, CancellationToken ct)
    {
        var keys = await Db.StoryEvents.Where(e => e.ProjectId == projectId && e.ChronologyKey != null && e.Id != excluding)
            .OrderBy(e => e.ChronologyKey).Select(e => new { e.Id, e.ChronologyKey }).ToListAsync(ct);
        var idx = keys.FindIndex(k => k.Id == beforeId);
        if (idx < 0) throw new NotFoundException("Story event", beforeId);
        return OrderKeys.Between(idx > 0 ? keys[idx - 1].ChronologyKey : null, keys[idx].ChronologyKey);
    }

    private async Task<string> KeyAfterAsync(Guid projectId, Guid? afterId, Guid? excluding, CancellationToken ct)
    {
        var keys = await Db.StoryEvents.Where(e => e.ProjectId == projectId && e.ChronologyKey != null && e.Id != excluding)
            .OrderBy(e => e.ChronologyKey).Select(e => new { e.Id, e.ChronologyKey }).ToListAsync(ct);
        if (afterId is null)
            return OrderKeys.Between(null, keys.FirstOrDefault()?.ChronologyKey);
        var idx = keys.FindIndex(k => k.Id == afterId);
        if (idx < 0) throw new NotFoundException("Story event", afterId);
        return OrderKeys.Between(keys[idx].ChronologyKey, idx + 1 < keys.Count ? keys[idx + 1].ChronologyKey : null);
    }

    private static void ValidateInterval(DateTimeOffset? earliest, DateTimeOffset? latest)
    {
        if (earliest is not null && latest is not null && earliest > latest)
            throw new DomainValidationException("invalid_interval", "Earliest must not be after latest.");
    }
}

// ---------- Scenes ----------
public sealed class SceneService(OntologyWriter w, ProjectAccess access)
{
    private FilmOsDbContext Db => w.Db;

    public async Task<SceneDto> CreateAsync(Guid projectId, CreateSceneRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var scene = new Scene
        {
            ProjectId = projectId,
            Title = Guard.Required(req.Title, "title", 500),
            Summary = Guard.Optional(req.Summary, "summary"),
            EstimatedDurationSeconds = NonNegative(req.EstimatedDurationSeconds),
            Color = req.Color,
        };
        ApplyHeading(scene, req.Heading);
        w.Register(scene);
        w.Audit(projectId, "scene.created", scene.Id, ObjectType.Scene);
        w.Emit("SceneCreated", projectId, scene.Id, scene.Version);
        await w.SaveAsync(ct);
        return scene.ToDto();
    }

    public async Task<IReadOnlyList<SceneDto>> ListAsync(Guid projectId, bool includeRetired, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var q = Db.Scenes.AsNoTracking().Where(s => s.ProjectId == projectId);
        if (!includeRetired) q = q.Where(s => s.Status != SceneStatus.Retired);
        return (await q.OrderBy(s => s.CreatedAt).ToListAsync(ct)).Select(s => s.ToDto()).ToList();
    }

    public async Task<SceneDetailDto> GetAsync(Guid projectId, Guid id, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var scene = await Db.Scenes.AsNoTracking().FirstOrDefaultAsync(s => s.ProjectId == projectId && s.Id == id, ct) ?? throw new NotFoundException("Scene", id);
        var rev = scene.LatestRevisionId is null ? null
            : await Db.SceneRevisions.AsNoTracking().FirstOrDefaultAsync(r => r.ScreenplayRevisionId == scene.LatestRevisionId && r.SceneId == id, ct);
        var count = await Db.SceneRevisions.CountAsync(r => r.SceneId == id, ct);
        return new SceneDetailDto(scene.ToDto(), rev?.Blocks ?? [], rev?.Characters ?? [], count);
    }

    public async Task<SceneDto> UpdateAsync(Guid projectId, Guid id, UpdateSceneRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var scene = await Db.Scenes.FirstOrDefaultAsync(s => s.ProjectId == projectId && s.Id == id, ct) ?? throw new NotFoundException("Scene", id);
        Guard.ExpectVersion("Scene", req.ExpectedVersion, scene.Version);
        var changed = new List<string>();
        if (req.Title is not null && req.Title != scene.Title) { scene.Title = Guard.Required(req.Title, "title", 500); changed.Add("title"); }
        if (req.Summary is not null && req.Summary != scene.Summary) { scene.Summary = Guard.Optional(req.Summary, "summary"); changed.Add("summary"); }
        if (req.Heading is not null && req.Heading != scene.Heading)
        {
            var before = (scene.Setting, scene.LocationName, scene.TimeOfDay);
            ApplyHeading(scene, req.Heading);
            changed.Add("heading");
            if (before.Setting != scene.Setting) changed.Add("setting");
            if (before.LocationName != scene.LocationName) changed.Add("location");
            if (before.TimeOfDay != scene.TimeOfDay) changed.Add("timeOfDay");
        }
        if (req.EstimatedDurationSeconds is not null) { scene.EstimatedDurationSeconds = NonNegative(req.EstimatedDurationSeconds); changed.Add("estimatedDuration"); }
        if (req.Color is not null) scene.Color = req.Color;
        if (req.Status is { } st && st != scene.Status)
        {
            scene.Status = st;
            changed.Add("status");
            await w.SetRetiredAsync(projectId, id, st == SceneStatus.Retired, ct);
        }
        w.Audit(projectId, "scene.updated", id, ObjectType.Scene, new { changed });
        if (changed.Count > 0) w.Emit("SceneChanged", projectId, id, scene.Version + 1, new { changedFields = changed });
        await w.SaveAsync(ct);
        return scene.ToDto();
    }

    internal static void ApplyHeading(Scene scene, string? heading)
    {
        if (string.IsNullOrWhiteSpace(heading)) { scene.Heading = null; return; }
        scene.Heading = heading.Trim();
        var parsed = FilmOS.Integrations.Fountain.SceneExtractor.ParseHeading(scene.Heading);
        scene.Setting = parsed.Setting;
        scene.LocationName = parsed.Location;
        scene.TimeOfDay = parsed.TimeOfDay;
    }

    private static int? NonNegative(int? v) =>
        v is < 0 ? throw new DomainValidationException("negative_duration", "Duration must be non-negative.") : v;
}

// ---------- Characters & sequences ----------
public sealed class CharacterService(OntologyWriter w, ProjectAccess access)
{
    private FilmOsDbContext Db => w.Db;

    public async Task<CharacterDto> CreateAsync(Guid projectId, UpsertCharacterRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var c = w.Register(new Character
        {
            ProjectId = projectId,
            Name = Guard.Required(req.Name, "name", 200),
            Aliases = req.Aliases ?? [],
            Description = req.Description,
            Motivation = req.Motivation,
            Arc = req.Arc,
        });
        w.Audit(projectId, "character.created", c.Id, ObjectType.Character);
        w.Emit("CharacterCreated", projectId, c.Id, c.Version);
        await w.SaveAsync(ct);
        return c.ToDto();
    }

    public async Task<IReadOnlyList<CharacterDto>> ListAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        return (await Db.Characters.AsNoTracking().Where(c => c.ProjectId == projectId).OrderBy(c => c.Name).ToListAsync(ct)).Select(c => c.ToDto()).ToList();
    }

    public async Task<CharacterDto> UpdateAsync(Guid projectId, Guid id, UpsertCharacterRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var c = await Db.Characters.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.Id == id, ct) ?? throw new NotFoundException("Character", id);
        Guard.ExpectVersion("Character", req.ExpectedVersion, c.Version);
        if (req.Name is not null) c.Name = Guard.Required(req.Name, "name", 200);
        if (req.Aliases is not null) c.Aliases = req.Aliases;
        if (req.Description is not null) c.Description = req.Description;
        if (req.Motivation is not null) c.Motivation = req.Motivation;
        if (req.Arc is not null) c.Arc = req.Arc;
        w.Audit(projectId, "character.updated", id, ObjectType.Character);
        w.Emit("CharacterChanged", projectId, id, c.Version + 1);
        await w.SaveAsync(ct);
        return c.ToDto();
    }
}

public sealed class SequenceService(OntologyWriter w, ProjectAccess access)
{
    private FilmOsDbContext Db => w.Db;

    public async Task<SequenceDto> CreateAsync(Guid projectId, UpsertSequenceRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        if (req.ParentId is { } p && !await Db.Sequences.AnyAsync(s => s.ProjectId == projectId && s.Id == p, ct))
            throw new NotFoundException("Parent sequence", p);
        var s = w.Register(new Sequence { ProjectId = projectId, Title = Guard.Required(req.Title, "title", 300), Description = req.Description, ParentId = req.ParentId, Color = req.Color });
        w.Audit(projectId, "sequence.created", s.Id, ObjectType.Sequence);
        await w.SaveAsync(ct);
        return s.ToDto();
    }

    public async Task<IReadOnlyList<SequenceDto>> ListAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        return (await Db.Sequences.AsNoTracking().Where(s => s.ProjectId == projectId).OrderBy(s => s.CreatedAt).ToListAsync(ct)).Select(s => s.ToDto()).ToList();
    }

    public async Task<SequenceDto> UpdateAsync(Guid projectId, Guid id, UpsertSequenceRequest req, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        var s = await Db.Sequences.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.Id == id, ct) ?? throw new NotFoundException("Sequence", id);
        Guard.ExpectVersion("Sequence", req.ExpectedVersion, s.Version);
        if (req.Title is not null) s.Title = Guard.Required(req.Title, "title", 300);
        if (req.Description is not null) s.Description = req.Description;
        if (req.Color is not null) s.Color = req.Color;
        if (req.ParentId is { } parent)
        {
            // Prevent parent cycles.
            var cursor = (Guid?)parent;
            var guard = 0;
            while (cursor is { } c && guard++ < 100)
            {
                if (c == id) throw new DomainValidationException("sequence_cycle", "A sequence cannot be nested inside itself.");
                cursor = await Db.Sequences.Where(x => x.Id == c && x.ProjectId == projectId).Select(x => x.ParentId).FirstOrDefaultAsync(ct);
            }
            s.ParentId = parent;
        }
        w.Audit(projectId, "sequence.updated", id, ObjectType.Sequence);
        await w.SaveAsync(ct);
        return s.ToDto();
    }
}
