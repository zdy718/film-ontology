using System.Security.Cryptography;
using System.Text;
using FilmOS.Application.Common;
using FilmOS.Application.Narrative;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Integrations.Connectors;
using FilmOS.Integrations.Fountain;
using FilmOS.Integrations.Identity;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Model;
using FilmOS.Ontology.Relations;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Integrations;

public enum ExportMode { Screenplay, Outline }

public sealed record FountainExportRequest(Guid? NarrativeVersionId, ExportMode Mode = ExportMode.Screenplay, bool IncludeIdMarkers = true,
    bool IncludeSceneNumbers = false, string? DraftStatus = "Draft — exported from Film OS");

public sealed record FidelityItem(string Field, string Fidelity, string? Note);

public sealed record FidelityReport(int ScenesExported, int ItemsSkipped, IReadOnlyList<string> Warnings, IReadOnlyList<FidelityItem> FieldMappings);

public sealed record FountainExportResult(string FileName, string Fountain, string ManifestFileName, string Manifest, string Sha256, FidelityReport Fidelity);

public sealed class ExportService(OntologyWriter w, ProjectAccess access, NarrativeService narrative)
{
    private FilmOsDbContext Db => w.Db;

    /// <summary>Preview has no side effects (spec §35: "An export preview lists losses … the user can cancel").</summary>
    public Task<FountainExportResult> PreviewAsync(Guid projectId, FountainExportRequest req, CancellationToken ct) => BuildAsync(projectId, req, ct);

    public async Task<FountainExportResult> ExportAsync(Guid projectId, FountainExportRequest req, CancellationToken ct)
    {
        var result = await BuildAsync(projectId, req, ct);
        w.Audit(projectId, "export.fountain", req.NarrativeVersionId, ObjectType.NarrativeVersion,
            new { result.Sha256, result.Fidelity.ScenesExported, result.Fidelity.ItemsSkipped, mode = req.Mode.ToString() });
        await w.SaveAsync(ct);
        return result;
    }

    private async Task<FountainExportResult> BuildAsync(Guid projectId, FountainExportRequest req, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var project = await Db.Projects.AsNoTracking().FirstAsync(p => p.Id == projectId, ct);
        var warnings = new List<string>();
        var skipped = 0;

        // Ordered list of (scene or provisional item) occurrences.
        var occurrences = new List<(Scene? Scene, NarrativeItemDto? Item)>();
        ScreenplayRevision? latestRevision = await Db.ScreenplayRevisions.AsNoTracking().Where(r => r.ProjectId == projectId)
            .OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(ct);

        if (req.NarrativeVersionId is { } versionId)
        {
            var detail = await narrative.GetVersionAsync(projectId, versionId, ct);
            var sceneIds = detail.Items.Where(i => i.SceneId is not null).Select(i => i.SceneId!.Value).Distinct().ToList();
            var scenes = await Db.Scenes.AsNoTracking().Where(s => sceneIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
            foreach (var item in detail.Items)
            {
                if (item.SceneId is { } sid && scenes.TryGetValue(sid, out var sc))
                {
                    if (sc.Status == SceneStatus.Retired) warnings.Add($"Scene \"{sc.Title}\" is retired but still placed in this version.");
                    occurrences.Add((sc, item));
                }
                else if (req.Mode == ExportMode.Outline) occurrences.Add((null, item));
                else skipped++;
            }
            if (skipped > 0)
                warnings.Add($"{skipped} provisional item(s) (events, ideas, labels) have no scene and were not exported. Use outline mode to include them.");
        }
        else
        {
            if (latestRevision is null) throw new DomainValidationException("nothing_to_export", "No screenplay revision exists; choose a narrative version to export.");
            var order = await Db.SceneRevisions.AsNoTracking().Where(r => r.ScreenplayRevisionId == latestRevision.Id).OrderBy(r => r.Ordinal).Select(r => r.SceneId).ToListAsync(ct);
            var scenes = await Db.Scenes.AsNoTracking().Where(s => order.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
            occurrences.AddRange(order.Select(id => ((Scene?)scenes[id], (NarrativeItemDto?)null)));
        }

        // Latest content per scene: match each scene's own LatestRevisionId explicitly.
        var placedScenes = occurrences.Where(o => o.Scene is not null).Select(o => o.Scene!).DistinctBy(s => s.Id).ToList();
        var revKeys = placedScenes.Where(s => s.LatestRevisionId is not null).Select(s => s.LatestRevisionId!.Value).Distinct().ToList();
        var revs = revKeys.Count == 0
            ? []
            : await Db.SceneRevisions.AsNoTracking().Where(r => revKeys.Contains(r.ScreenplayRevisionId)).ToListAsync(ct);
        var revByPair = revs.GroupBy(r => (r.ScreenplayRevisionId, r.SceneId))
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Ordinal).First());
        var content = new Dictionary<Guid, SceneRevision>();
        foreach (var sc in placedScenes)
            if (sc.LatestRevisionId is { } rid && revByPair.TryGetValue((rid, sc.Id), out var sr))
                content[sc.Id] = sr;

        // Sequence names for outline sections.
        var sequences = await Db.Sequences.AsNoTracking().Where(s => s.ProjectId == projectId).ToDictionaryAsync(s => s.Id, s => s.Title, ct);

        var exportScenes = new List<ExportScene>();
        var manifestScenes = new List<ManifestScene>();
        var seen = new HashSet<Guid>();
        Guid? lastSequence = null;
        foreach (var (scene, item) in occurrences)
        {
            var blocks = new List<ExportBlock>();
            if (req.Mode == ExportMode.Outline && item?.SequenceId is { } seq && seq != lastSequence && sequences.TryGetValue(seq, out var seqTitle))
            {
                blocks.Add(new ExportBlock(FountainElementType.Section, seqTitle));
                lastSequence = seq;
            }

            if (scene is null)
            {
                // Outline-only provisional occurrence: forced heading plus synopsis. No invented dialogue.
                blocks.Add(new ExportBlock(FountainElementType.Synopsis, item!.Note ?? item.DisplayTitle));
                blocks.Add(new ExportBlock(FountainElementType.Note, $"filmos:provisional kind={item.Kind}"));
                exportScenes.Add(new ExportScene(null, $"TBD - {item.DisplayTitle.ToUpperInvariant()}", null, blocks));
                continue;
            }

            var repeat = !seen.Add(scene.Id);
            var heading = scene.Heading ?? scene.Title.ToUpperInvariant();
            if (scene.Heading is null) warnings.Add($"Scene \"{scene.Title}\" has no heading; exported as a forced heading.");

            if (repeat && req.IncludeIdMarkers)
                blocks.Add(new ExportBlock(FountainElementType.Note, SceneExtractor.RepeatNote(scene.Id)));

            if (req.Mode == ExportMode.Outline || !content.TryGetValue(scene.Id, out var rev))
            {
                if (scene.Summary is not null) blocks.Add(new ExportBlock(FountainElementType.Synopsis, scene.Summary));
                if (req.Mode == ExportMode.Screenplay && scene.Summary is null)
                    warnings.Add($"Scene \"{scene.Title}\" has no script content yet; only its heading was exported.");
            }
            else
            {
                blocks.AddRange(rev.Blocks.Select(b => new ExportBlock(b.Type, b.Text, b.Dual)));
            }

            exportScenes.Add(new ExportScene(repeat ? null : scene.Id, heading, scene.SceneNumber, blocks));
            if (!repeat)
            {
                var fp = SceneExtractor.Fingerprint(heading, blocks.Select(b => (b.Type, b.Text)));
                manifestScenes.Add(new ManifestScene(scene.Id, exportScenes.Count, heading, fp));
            }
        }

        if (exportScenes.Count == 0) warnings.Add("Nothing to export: the selection contains no scenes.");

        var titlePage = new List<KeyValuePair<string, string>>();
        if (latestRevision is not null) titlePage.AddRange(latestRevision.TitlePage.Select(kv => new KeyValuePair<string, string>(kv.Key, kv.Value)));
        if (!titlePage.Any(kv => kv.Key.Equals("Title", StringComparison.OrdinalIgnoreCase)))
            titlePage.Insert(0, new("Title", project.Title));

        var fountain = FountainWriter.Write(titlePage, exportScenes,
            new ExportOptions(req.IncludeIdMarkers, req.IncludeSceneNumbers, req.DraftStatus));
        var sha = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(fountain)));
        var manifest = new IdentityManifest(IdentityManifest.SchemaId, projectId, req.NarrativeVersionId, w.Now, sha, manifestScenes);

        var baseName = Slug(project.Title) + (req.Mode == ExportMode.Outline ? "-outline" : "");
        var fidelity = new FidelityReport(exportScenes.Count, skipped, warnings.Distinct().ToList(),
            FountainConnector.Manifest.FieldMappings.Select(f => new FidelityItem(f.Field, f.Fidelity.ToString(), f.Note)).ToList());
        return new FountainExportResult(baseName + ".fountain", fountain, baseName + ".filmos.json", manifest.ToJson(), sha, fidelity);
    }

    private static string Slug(string title)
    {
        var s = new string(title.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
        while (s.Contains("--")) s = s.Replace("--", "-");
        s = s.Trim('-');
        return s.Length == 0 ? "screenplay" : s.Length > 60 ? s[..60] : s;
    }
}

/// <summary>Portable narrative JSON (spec §34 minimum standalone output). Excludes others' private ideas.</summary>
public sealed class ProjectExportService(FilmOsDbContext db, ProjectAccess access, RequestContext ctx)
{
    public const string Schema = "filmos.project-export/1";

    public async Task<object> ExportAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var user = ctx.RequireUser();
        var project = await db.Projects.AsNoTracking().FirstAsync(p => p.Id == projectId, ct);
        var ideas = await db.Ideas.AsNoTracking().Where(i => i.ProjectId == projectId && (i.Visibility == Visibility.Project || i.AuthorId == user)).ToListAsync(ct);
        var hiddenIdeas = (await db.Ideas.AsNoTracking().Where(i => i.ProjectId == projectId && i.Visibility == Visibility.Private && i.AuthorId != user).Select(i => i.Id).ToListAsync(ct)).ToHashSet();
        var versions = await db.NarrativeVersions.AsNoTracking().Where(v => v.ProjectId == projectId && (v.Visibility == Visibility.Project || v.AuthorId == user)).ToListAsync(ct);
        var versionIds = versions.Select(v => v.Id).ToHashSet();
        var items = await db.NarrativeItems.AsNoTracking().Where(i => i.ProjectId == projectId).OrderBy(i => i.NarrativeVersionId).ThenBy(i => i.OrderKey).ToListAsync(ct);
        var relations = await db.Relations.AsNoTracking().Where(r => r.ProjectId == projectId && r.Status != RelationStatus.Rejected).ToListAsync(ct);
        return new
        {
            schema = Schema,
            exportedAt = DateTimeOffset.UtcNow,
            project = new { project.Id, project.Title, project.Format, project.TimeZone, frameRate = $"{project.FrameRateNumerator}/{project.FrameRateDenominator}", project.Logline },
            ideas,
            storyEvents = await db.StoryEvents.AsNoTracking().Where(e => e.ProjectId == projectId).ToListAsync(ct),
            scenes = await db.Scenes.AsNoTracking().Where(s => s.ProjectId == projectId).ToListAsync(ct),
            characters = await db.Characters.AsNoTracking().Where(c => c.ProjectId == projectId).ToListAsync(ct),
            sequences = await db.Sequences.AsNoTracking().Where(s => s.ProjectId == projectId).ToListAsync(ct),
            narrativeVersions = versions,
            narrativeItems = items.Where(i => versionIds.Contains(i.NarrativeVersionId) && !(i.IdeaId is { } id && hiddenIdeas.Contains(id))),
            relations = relations.Where(r => !hiddenIdeas.Contains(r.SourceId) && !hiddenIdeas.Contains(r.TargetId)),
            screenplayRevisions = await db.ScreenplayRevisions.AsNoTracking().Where(r => r.ProjectId == projectId).ToListAsync(ct),
            sceneRevisions = await db.SceneRevisions.AsNoTracking().Where(r => r.ProjectId == projectId).ToListAsync(ct),
        };
    }
}
