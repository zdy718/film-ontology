using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FilmOS.Application.Common;
using FilmOS.Application.Narrative;
using FilmOS.Infrastructure.Persistence;
using FilmOS.Infrastructure.Storage;
using FilmOS.Integrations.Connectors;
using FilmOS.Integrations.Fountain;
using FilmOS.Integrations.Identity;
using FilmOS.Integrations.Model;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Ordering;
using FilmOS.Ontology.Relations;
using Microsoft.EntityFrameworkCore;

namespace FilmOS.Application.Integrations;

public sealed record ImportOptions(bool CreateNarrativeVersion = true, string? NarrativeVersionLabel = null, string? IdempotencyKey = null);

public sealed record ImportSceneOutcome(int Ordinal, string Heading, Guid SceneId, string Outcome, string Method, Guid? ReconciliationCaseId, IReadOnlyList<string> ChangedFields);

public sealed record ImportRunDto(
    Guid Id, string Status, string Direction, string? FileName, string? ArtifactSha256, string ParserVersion, string MappingVersion,
    JsonElement Counts, JsonElement Diagnostics, Guid? DuplicateOfRunId, Guid? ScreenplayRevisionId, Guid? NarrativeVersionId,
    string? Error, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt);

public sealed record ImportResult(ImportRunDto Run, IReadOnlyList<ImportSceneOutcome> Scenes, IReadOnlyList<Guid> MissingSceneIds, bool NoSemanticChanges);

/// <summary>
/// External round-trip ingestion (spec §35–36):
/// raw artifact vault → normalize → identity reconciliation → validate → commit (objects + provenance + outbox) atomically.
/// </summary>
public sealed class FountainImportService(OntologyWriter w, IProjectAuthorizer access, RequestContext ctx, RelationService relations, Idempotency idempotency, IArtifactStore artifacts)
{
    public const string MappingVersion = "fountain-mapping/0.1.0";
    private FilmOsDbContext Db => w.Db;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<ImportResult> ImportAsync(Guid projectId, string? fileName, byte[] content, string? manifestJson, ImportOptions options, CancellationToken ct) =>
        idempotency.RunAsync(projectId, options.IdempotencyKey, "fountain-import", () => ImportCoreAsync(projectId, fileName, content, manifestJson, options, ct), ct);

    private async Task<ImportResult> ImportCoreAsync(Guid projectId, string? fileName, byte[] content, string? manifestJson, ImportOptions options, CancellationToken ct)
    {
        await access.WriteAsync(projectId, ct);
        if (content.Length == 0) throw new DomainValidationException("empty_file", "The uploaded file is empty.");
        if (content.Length > FountainParser.MaxInputBytes)
            throw new DomainValidationException("file_too_large", $"Fountain files are limited to {FountainParser.MaxInputBytes / 1024 / 1024} MB.");
        string text;
        try { text = new UTF8Encoding(false, true).GetString(content); }
        catch (DecoderFallbackException) { throw new DomainValidationException("invalid_encoding", "Fountain files must be UTF-8 text."); }
        if (text.Contains('\0')) throw new DomainValidationException("binary_content", "The file appears to be binary, not Fountain text.");

        var sha = Convert.ToHexStringLower(SHA256.HashData(content));
        var connection = await EnsureConnectionAsync(projectId, ct);
        var safeName = SanitizeFileName(fileName);

        await using var tx = Db.Database.CurrentTransaction is null ? await Db.Database.BeginTransactionAsync(ct) : null;

        // INT-05: an identical artifact is a no-op that points at the original run.
        var existingArtifact = await artifacts.FindByShaAsync(projectId, sha, ct);
        if (existingArtifact is not null)
        {
            var prior = await Db.ImportRuns.AsNoTracking()
                .Where(r => r.SourceArtifactId == existingArtifact.Id && r.Status == RunStatus.Succeeded)
                .OrderBy(r => r.StartedAt).FirstOrDefaultAsync(ct);
            var dup = new ImportRun
            {
                ProjectId = projectId,
                ConnectionId = connection.Id,
                SourceArtifactId = existingArtifact.Id,
                Status = RunStatus.Duplicate,
                ParserVersion = FountainParser.Version,
                MappingVersion = MappingVersion,
                DuplicateOfRunId = prior?.Id,
                ScreenplayRevisionId = prior?.ScreenplayRevisionId,
                CorrelationId = ctx.CorrelationId,
                StartedBy = ctx.UserId,
                StartedAt = w.Now,
                FinishedAt = w.Now,
                Counts = JsonSerializer.SerializeToDocument(new { duplicate = true }, Json),
            };
            Db.ImportRuns.Add(dup);
            w.Audit(projectId, "import.duplicate", changes: new { sha, priorRunId = prior?.Id });
            await w.SaveAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);
            return new ImportResult(ToDto(dup, existingArtifact.FileName, sha), [], [], true);
        }

        var artifact = await artifacts.StageAsync(projectId, sha, "text/x-fountain", safeName, content, ctx.UserId, ct);
        var run = new ImportRun
        {
            ProjectId = projectId,
            ConnectionId = connection.Id,
            SourceArtifactId = artifact.Id,
            Status = RunStatus.Running,
            ParserVersion = FountainParser.Version,
            MappingVersion = MappingVersion,
            CorrelationId = ctx.CorrelationId,
            StartedBy = ctx.UserId,
            StartedAt = w.Now,
        };
        Db.ImportRuns.Add(run);

        // ---- Normalize ----
        var doc = FountainParser.Parse(text);
        var script = SceneExtractor.Extract(doc);
        var manifest = IdentityManifest.TryParse(manifestJson);
        var diagnostics = doc.Diagnostics.Select(d => (object)new { d.Line, severity = d.Severity.ToString(), d.Code, d.Message }).ToList();
        if (manifestJson is not null && manifest is null)
            diagnostics.Add(new { line = 0, severity = "Warning", code = "invalid_manifest", message = "The identity manifest could not be read and was ignored." });
        if (manifest is not null && manifest.ProjectId != projectId)
        {
            diagnostics.Add(new { line = 0, severity = "Warning", code = "foreign_manifest", message = "The identity manifest belongs to another project and was ignored." });
            manifest = null;
        }

        // ---- Load canonical state ----
        var scenes = await Db.Scenes.Where(s => s.ProjectId == projectId).ToListAsync(ct);
        var sceneById = scenes.ToDictionary(s => s.Id);
        var latestRevisions = await LatestSceneRevisionsAsync(projectId, ct);
        var existing = scenes.Select(s =>
        {
            latestRevisions.TryGetValue(s.Id, out var lr);
            return new ExistingScene(s.Id, s.Heading, s.ContentFingerprint, lr?.Rev.Characters ?? [], lr?.Prev, lr?.Next,
                lr is null ? s.Summary ?? "" : string.Join('\n', lr.Rev.Blocks.Select(b => b.Text)), s.Status == SceneStatus.Retired);
        }).ToList();

        var incoming = script.Scenes.Select((s, idx) => new IncomingScene(
            s.Ordinal, s.Heading, s.Fingerprint, s.Characters, s.MarkerId, ManifestIdFor(manifest, s),
            idx > 0 ? script.Scenes[idx - 1].Heading : null,
            idx + 1 < script.Scenes.Count ? script.Scenes[idx + 1].Heading : null,
            string.Join('\n', s.Elements.Select(e => e.Text)), s.RepeatOfId)).ToList();

        // ---- Reconcile identity ----
        var decisions = SceneMatcher.Match(incoming, existing);

        // No semantic change: same ordered (scene, fingerprint) list as the latest revision.
        var parentRevision = await Db.ScreenplayRevisions.Where(r => r.ProjectId == projectId).OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync(ct);
        if (parentRevision is not null && decisions.All(d => d.Kind == MatchKind.Matched))
        {
            var parentOrder = await Db.SceneRevisions.AsNoTracking().Where(r => r.ScreenplayRevisionId == parentRevision.Id)
                .OrderBy(r => r.Ordinal).Select(r => new { r.SceneId, r.Fingerprint }).ToListAsync(ct);
            var sameOrder = parentOrder.Count == decisions.Count &&
                parentOrder.Zip(decisions, (p, d) => (p, d)).All(x => x.p.SceneId == x.d.SceneId && x.p.Fingerprint == incoming[x.d.Ordinal - 1].Fingerprint);
            var titlePageSame = parentRevision.TitlePage.OrderBy(k => k.Key).SequenceEqual(ToTitleDict(script.TitlePage).OrderBy(k => k.Key));
            if (sameOrder && titlePageSame)
            {
                run.Status = RunStatus.Succeeded;
                run.ScreenplayRevisionId = parentRevision.Id;
                run.FinishedAt = w.Now;
                run.Counts = JsonSerializer.SerializeToDocument(new { scenes = decisions.Count, unchanged = decisions.Count, noSemanticChanges = true }, Json);
                run.Diagnostics = JsonSerializer.SerializeToDocument(diagnostics, Json);
                w.Audit(projectId, "import.no_semantic_changes", changes: new { sha, runId = run.Id });
                await w.SaveAsync(ct);
                if (tx is not null) await tx.CommitAsync(ct);
                return new ImportResult(ToDto(run, safeName, sha),
                    decisions.Select(d => new ImportSceneOutcome(d.Ordinal, incoming[d.Ordinal - 1].Heading, d.SceneId!.Value, "unchanged", d.Method, null, [])).ToList(),
                    [], true);
            }
        }

        // ---- Commit ----
        var revision = w.Register(new ScreenplayRevision
        {
            ProjectId = projectId,
            ParentId = parentRevision?.Id,
            Origin = RevisionOrigin.Import,
            SourceArtifactId = artifact.Id,
            ImportRunId = run.Id,
            Label = $"{safeName ?? "Imported script"} · {w.Now:yyyy-MM-dd HH:mm}",
            Checksum = sha,
            TitlePage = ToTitleDict(script.TitlePage),
            SceneCount = script.Scenes.Count,
            CreatedBy = ctx.UserId,
        });
        run.ScreenplayRevisionId = revision.Id;

        var createdCharacters = new HashSet<Guid>();
        var characterMap = await EnsureCharactersAsync(projectId, script.Scenes.SelectMany(s => s.Characters).Distinct().ToList(), createdCharacters, ct);
        var existingFeatures = (await Db.Relations.AsNoTracking()
            .Where(r => r.ProjectId == projectId && r.Type == RelationTypes.Features && r.Status == RelationStatus.Asserted)
            .Select(r => new { r.SourceId, r.TargetId }).ToListAsync(ct)).Select(x => (x.SourceId, x.TargetId)).ToHashSet();

        var outcomes = new List<ImportSceneOutcome>();
        var counts = new Dictionary<string, int> { ["scenes"] = script.Scenes.Count, ["created"] = 0, ["changed"] = 0, ["unchanged"] = 0, ["ambiguous"] = 0, ["restored"] = 0 };
        var placementOrder = new List<Guid>();

        foreach (var decision in decisions)
        {
            var src = script.Scenes[decision.Ordinal - 1];
            Scene scene;
            string outcome;
            Guid? caseId = null;
            var changed = new List<string>();

            switch (decision.Kind)
            {
                case MatchKind.Matched:
                    scene = sceneById[decision.SceneId!.Value];
                    if (scene.Status == SceneStatus.Retired)
                    {
                        scene.Status = SceneStatus.Draft;
                        await w.SetRetiredAsync(projectId, scene.Id, false, ct);
                        changed.Add("status");
                        counts["restored"]++;
                    }
                    changed.AddRange(ApplySource(scene, src));
                    outcome = changed.Count == 0 ? "unchanged" : "changed";
                    counts[outcome]++;
                    break;

                case MatchKind.New:
                    scene = NewScene(projectId, src);
                    w.Register(scene);
                    sceneById[scene.Id] = scene;
                    changed.AddRange(["heading", "blocks"]);
                    outcome = "created";
                    counts["created"]++;
                    break;

                default:
                    // INT-10: a provisional scene keeps the import usable; a human decides its identity.
                    scene = NewScene(projectId, src);
                    scene.Status = SceneStatus.Provisional;
                    w.Register(scene);
                    sceneById[scene.Id] = scene;
                    var rc = new ReconciliationCase
                    {
                        ProjectId = projectId,
                        ImportRunId = run.Id,
                        ScreenplayRevisionId = revision.Id,
                        SourceOrdinal = src.Ordinal,
                        SourceLabel = src.Heading,
                        Reason = decision.Reason ?? "Uncertain identity.",
                        Candidates = JsonSerializer.SerializeToDocument(decision.Candidates, Json),
                        Incoming = JsonSerializer.SerializeToDocument(new { src.Ordinal, src.Heading, src.Fingerprint, src.Characters, src.Line }, Json),
                        ProvisionalSceneId = scene.Id,
                        CreatedAt = w.Now,
                    };
                    Db.ReconciliationCases.Add(rc);
                    caseId = rc.Id;
                    outcome = "needs_review";
                    counts["ambiguous"]++;
                    break;
            }

            var sceneRev = new SceneRevision
            {
                ProjectId = projectId,
                SceneId = scene.Id,
                ScreenplayRevisionId = revision.Id,
                Ordinal = src.Ordinal,
                Heading = src.Heading,
                Blocks = src.Elements.Select(e => new ScriptBlock(e.Type, e.Text, e.Dual)).ToList(),
                Fingerprint = src.Fingerprint,
                Characters = src.Characters.ToList(),
                CreatedAt = w.Now,
            };
            Db.SceneRevisions.Add(sceneRev);
            scene.LatestRevisionId = revision.Id;
            placementOrder.Add(scene.Id);

            foreach (var name in src.Characters)
            {
                var charId = characterMap[name];
                if (existingFeatures.Add((scene.Id, charId)))
                    relations.Stage(projectId, RelationTypes.Features, scene.Id, ObjectType.Scene, charId, ObjectType.Character, RelationStrength.Strict, Origin.Import, null);
            }

            await UpsertBindingAsync(projectId, connection.Id, ExternalProjectKey(script, safeName), SourceExternalId(src), scene.Id, sha, src.Fingerprint, ct);
            Db.Provenance.Add(new ObjectProvenance
            {
                ProjectId = projectId,
                ObjectId = scene.Id,
                ImportRunId = run.Id,
                SourceArtifactId = artifact.Id,
                ArtifactSha256 = sha,
                SourceRevision = sha[..12],
                ParserVersion = FountainParser.Version,
                MappingVersion = MappingVersion,
                MatchMethod = decision.Method,
                FieldPaths = changed.Count == 0 ? ["(no change)"] : changed,
                Evidence = JsonSerializer.SerializeToDocument(new { line = src.Line, ordinal = src.Ordinal, sceneNumber = src.SceneNumber, src.SectionPath }, Json),
                RecordedAt = w.Now,
            });

            if (outcome == "created") w.Emit("SceneCreated", projectId, scene.Id, scene.Version, new { origin = "import" });
            else if (outcome == "changed") w.Emit("ExternalRevisionAccepted", projectId, scene.Id, scene.Version + 1, new { changedFields = changed, sourceConnectionId = connection.Id });
            else if (caseId is not null) w.Emit("ReconciliationCaseOpened", projectId, caseId, 1, new { sceneId = scene.Id });

            outcomes.Add(new ImportSceneOutcome(src.Ordinal, src.Heading, scene.Id, outcome, decision.Method, caseId, changed));
        }

        // Scenes present in the previous revision but absent now: missing, never cascade-deleted (spec §36).
        var missing = new List<Guid>();
        if (parentRevision is not null)
        {
            var previous = await Db.SceneRevisions.AsNoTracking().Where(r => r.ScreenplayRevisionId == parentRevision.Id).Select(r => r.SceneId).ToListAsync(ct);
            var present = placementOrder.ToHashSet();
            missing = previous.Where(id => !present.Contains(id)).Distinct().ToList();
            foreach (var b in await Db.ExternalBindings.Where(b => b.ConnectionId == connection.Id && missing.Contains(b.CanonicalId)).ToListAsync(ct))
                b.Status = BindingStatus.Missing;
            foreach (var id in missing)
                diagnostics.Add(new { line = 0, severity = "Info", code = "scene_missing_from_source", message = $"Scene {id} is not in this file. It was kept (not retired); retire it explicitly if it was cut." });
        }
        counts["missing"] = missing.Count;
        counts["charactersCreated"] = createdCharacters.Count;

        // Narrative presentation mirroring the script order.
        if (options.CreateNarrativeVersion && placementOrder.Count > 0)
            run.NarrativeVersionId = await PlaceInNarrativeAsync(projectId, placementOrder, options.NarrativeVersionLabel ?? $"Script order · {safeName ?? "import"}", ct);

        run.Status = RunStatus.Succeeded;
        run.FinishedAt = w.Now;
        run.Counts = JsonSerializer.SerializeToDocument(counts, Json);
        run.Diagnostics = JsonSerializer.SerializeToDocument(diagnostics, Json);
        w.Audit(projectId, "import.fountain", revision.Id, ObjectType.ScreenplayRevision, new { sha, counts, runId = run.Id });
        w.Emit("ScreenplayRevisionImported", projectId, revision.Id, revision.Version, new { runId = run.Id, sceneCount = script.Scenes.Count });
        await w.SaveAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return new ImportResult(ToDto(run, safeName, sha), outcomes, missing, false);
    }

    public async Task<IReadOnlyList<ImportRunDto>> ListRunsAsync(Guid projectId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var rows = await (from r in Db.ImportRuns.AsNoTracking()
                          where r.ProjectId == projectId
                          join a in Db.SourceArtifacts.AsNoTracking() on r.SourceArtifactId equals a.Id into aj
                          from a in aj.DefaultIfEmpty()
                          orderby r.StartedAt descending
                          select new { r, a.FileName, a.Sha256 }).Take(200).ToListAsync(ct);
        return rows.Select(x => ToDto(x.r, x.FileName, x.Sha256)).ToList();
    }

    public async Task<ImportRunDto> GetRunAsync(Guid projectId, Guid runId, CancellationToken ct)
    {
        await access.ReadAsync(projectId, ct);
        var r = await Db.ImportRuns.AsNoTracking().FirstOrDefaultAsync(x => x.ProjectId == projectId && x.Id == runId, ct) ?? throw new NotFoundException("Import run", runId);
        var a = r.SourceArtifactId is null ? null : await Db.SourceArtifacts.AsNoTracking().Where(x => x.Id == r.SourceArtifactId).Select(x => new { x.FileName, x.Sha256 }).FirstOrDefaultAsync(ct);
        return ToDto(r, a?.FileName, a?.Sha256);
    }

    // ---------- helpers ----------

    private static Guid? ManifestIdFor(IdentityManifest? manifest, ExtractedScene s)
    {
        if (manifest is null) return null;
        var byFp = manifest.Scenes.Where(m => m.Fingerprint == s.Fingerprint).ToList();
        if (byFp.Count == 1) return byFp[0].CanonicalId;
        // Fall back to ordinal + identical normalized heading (tolerates edited content in an unchanged position).
        var byPos = manifest.Scenes.FirstOrDefault(m => m.Ordinal == s.Ordinal &&
            SceneExtractor.NormalizeHeading(m.Heading) == SceneExtractor.NormalizeHeading(s.Heading));
        return byPos?.CanonicalId;
    }

    private static Scene NewScene(Guid projectId, ExtractedScene src)
    {
        var scene = new Scene { ProjectId = projectId, Status = SceneStatus.Draft };
        ApplySource(scene, src);
        return scene;
    }

    /// <summary>Applies normalized source values and returns the changed field paths.</summary>
    private static List<string> ApplySource(Scene scene, ExtractedScene src)
    {
        var changed = new List<string>();
        if (scene.Heading != src.Heading)
        {
            if (scene.Setting != src.Parsed.Setting) changed.Add("setting");
            if (scene.LocationName != src.Parsed.Location) changed.Add("location");
            if (scene.TimeOfDay != src.Parsed.TimeOfDay) changed.Add("timeOfDay");
            changed.Add("heading");
            scene.Heading = src.Heading;
            scene.Setting = src.Parsed.Setting;
            scene.LocationName = src.Parsed.Location;
            scene.TimeOfDay = src.Parsed.TimeOfDay;
        }
        if (scene.ContentFingerprint != src.Fingerprint)
        {
            if (scene.ContentFingerprint is not null) changed.Add("blocks");
            scene.ContentFingerprint = src.Fingerprint;
        }
        if (scene.SceneNumber != src.SceneNumber) { scene.SceneNumber = src.SceneNumber; if (src.SceneNumber is not null) changed.Add("sceneNumber"); }
        if (string.IsNullOrWhiteSpace(scene.Title)) scene.Title = TitleFrom(src);
        if (src.Synopsis is not null && scene.Summary != src.Synopsis) { scene.Summary = src.Synopsis; changed.Add("summary"); }
        if (scene.Status == SceneStatus.Provisional) scene.Status = SceneStatus.Draft;
        return changed.Distinct().ToList();
    }

    private static string TitleFrom(ExtractedScene s)
    {
        var loc = s.Parsed.Location ?? s.Heading;
        return s.Parsed.TimeOfDay is null ? loc : $"{loc} ({s.Parsed.TimeOfDay.ToLowerInvariant()})";
    }

    private sealed record LatestRev(SceneRevision Rev, string? Prev, string? Next);

    private async Task<Dictionary<Guid, LatestRev>> LatestSceneRevisionsAsync(Guid projectId, CancellationToken ct)
    {
        var result = new Dictionary<Guid, LatestRev>();
        // Context from the latest revision, plus content for scenes whose latest revision is older.
        var sceneLatest = await Db.Scenes.AsNoTracking().Where(s => s.ProjectId == projectId && s.LatestRevisionId != null)
            .Select(s => new { s.Id, s.LatestRevisionId }).ToListAsync(ct);
        var revIds = sceneLatest.Select(s => s.LatestRevisionId!.Value).Distinct().ToList();
        var revs = await Db.SceneRevisions.AsNoTracking().Where(r => revIds.Contains(r.ScreenplayRevisionId)).ToListAsync(ct);
        var byRevision = revs.GroupBy(r => r.ScreenplayRevisionId).ToDictionary(g => g.Key, g => g.OrderBy(r => r.Ordinal).ToList());
        foreach (var s in sceneLatest)
        {
            if (!byRevision.TryGetValue(s.LatestRevisionId!.Value, out var list)) continue;
            var idx = list.FindIndex(r => r.SceneId == s.Id);
            if (idx < 0) continue;
            result[s.Id] = new LatestRev(list[idx], idx > 0 ? list[idx - 1].Heading : null, idx + 1 < list.Count ? list[idx + 1].Heading : null);
        }
        return result;
    }

    private async Task<Dictionary<string, Guid>> EnsureCharactersAsync(Guid projectId, List<string> names, HashSet<Guid> createdCharacters, CancellationToken ct)
    {
        var existing = await Db.Characters.Where(c => c.ProjectId == projectId).ToListAsync(ct);
        var map = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in existing)
        {
            map.TryAdd(c.Name.ToUpperInvariant(), c.Id);
            foreach (var a in c.Aliases) map.TryAdd(a.ToUpperInvariant(), c.Id);
        }
        foreach (var name in names)
        {
            if (map.ContainsKey(name)) continue;
            var c = w.Register(new Character { ProjectId = projectId, Name = ToDisplayName(name) });
            createdCharacters.Add(c.Id);
            map[name] = c.Id;
            w.Emit("CharacterCreated", projectId, c.Id, c.Version, new { origin = "import" });
        }
        return map;
    }

    private static string ToDisplayName(string upper) =>
        string.Join(' ', upper.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Length <= 1 ? p : char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));

    private async Task<Guid> PlaceInNarrativeAsync(Guid projectId, List<Guid> sceneIds, string label, CancellationToken ct)
    {
        // Reuse an empty "Main" draft so that a first import needs no extra steps; otherwise create a new version.
        var user = ctx.RequireUser();
        var target = await Db.NarrativeVersions
            .Where(v => v.ProjectId == projectId && v.State == NarrativeVersionState.Draft && v.Visibility == Visibility.Project)
            .Where(v => !Db.NarrativeItems.Any(i => i.NarrativeVersionId == v.Id))
            .OrderBy(v => v.CreatedAt).FirstOrDefaultAsync(ct);
        if (target is null)
        {
            target = w.Register(new NarrativeVersion { ProjectId = projectId, Label = Guard.Required(label, "label", 200), AuthorId = user });
        }
        var keys = OrderKeys.EvenlySpaced(sceneIds.Count);
        for (var i = 0; i < sceneIds.Count; i++)
            w.Register(new NarrativeItem { ProjectId = projectId, NarrativeVersionId = target.Id, OrderKey = keys[i], SceneId = sceneIds[i] });
        w.Emit("NarrativeOrderChanged", projectId, target.Id, target.Version, new { change = "imported", count = sceneIds.Count });
        return target.Id;
    }

    private static string SourceExternalId(ExtractedScene src)
    {
        var raw = !string.IsNullOrWhiteSpace(src.SceneNumber)
            ? $"fountain:num:{src.SceneNumber.Trim()}"
            : $"fountain:ord:{src.Ordinal}:{SceneExtractor.NormalizeHeading(src.Heading)}";
        return raw.Length > 280 ? raw[..280] : raw;
    }

    private async Task UpsertBindingAsync(Guid projectId, Guid connectionId, string externalProjectKey, string externalId, Guid sceneId, string sha, string fingerprint, CancellationToken ct)
    {
        // Prefer an existing binding for this canonical scene in the same source project, so renumbered/renamed scenes stay bound.
        var binding = await Db.ExternalBindings.FirstOrDefaultAsync(b => b.ConnectionId == connectionId && b.ExternalProjectKey == externalProjectKey &&
            b.ObjectType == ObjectType.Scene && b.CanonicalId == sceneId, ct)
            ?? Db.ExternalBindings.Local.FirstOrDefault(b => b.ConnectionId == connectionId && b.ExternalProjectKey == externalProjectKey && b.ObjectType == ObjectType.Scene && b.CanonicalId == sceneId);
        if (binding is null)
        {
            // Ensure the source-native external key does not collide with an existing binding for another scene.
            var key = externalId;
            var collision = await Db.ExternalBindings.AnyAsync(b => b.ConnectionId == connectionId && b.ExternalProjectKey == externalProjectKey &&
                                b.ObjectType == ObjectType.Scene && b.ExternalId == key, ct)
                            || Db.ExternalBindings.Local.Any(b => b.ConnectionId == connectionId && b.ExternalProjectKey == externalProjectKey &&
                                b.ObjectType == ObjectType.Scene && b.ExternalId == key);
            if (collision) key = $"{externalId}#{sceneId.ToString("N")[..8]}";
            Db.ExternalBindings.Add(new ExternalObjectBinding
            {
                ProjectId = projectId,
                ConnectionId = connectionId,
                ExternalProjectKey = externalProjectKey,
                ObjectType = ObjectType.Scene,
                ExternalId = key,
                CanonicalId = sceneId,
                SourceRevision = sha[..12],
                LastSeenHash = fingerprint,
                CreatedAt = w.Now,
                UpdatedAt = w.Now,
            });
        }
        else
        {
            binding.SourceRevision = sha[..12];
            binding.LastSeenHash = fingerprint;
            binding.Status = BindingStatus.Active;
            binding.UpdatedAt = w.Now;
        }
    }

    private static string ExternalProjectKey(ExtractedScript script, string? fileName)
    {
        var title = script.TitlePage.FirstOrDefault(kv => kv.Key.Equals("Title", StringComparison.OrdinalIgnoreCase)).Value;
        var key = !string.IsNullOrWhiteSpace(title) ? title : Path.GetFileNameWithoutExtension(fileName ?? "untitled");
        key = key.Split('\n')[0].Trim();
        return "fountain:" + (key.Length > 200 ? key[..200] : key).ToLowerInvariant();
    }

    private async Task<Connection> EnsureConnectionAsync(Guid projectId, CancellationToken ct)
    {
        var c = await Db.Connections.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.ConnectorType == FountainConnector.Type, ct);
        if (c is not null) return c;
        c = new Connection
        {
            ProjectId = projectId,
            ConnectorType = FountainConnector.Type,
            ConnectorVersion = FountainConnector.Manifest.Version,
            Name = "Fountain files (manual)",
            Capabilities = JsonSerializer.SerializeToDocument(FountainConnector.Manifest.Capabilities, Json),
        };
        Db.Connections.Add(c);
        await Db.SaveChangesAsync(ct);
        return c;
    }

    private static Dictionary<string, string> ToTitleDict(IReadOnlyList<KeyValuePair<string, string>> tp)
    {
        var d = new Dictionary<string, string>();
        foreach (var (k, v) in tp) d[k] = d.TryGetValue(k, out var prev) ? prev + "\n" + v : v;
        return d;
    }

    private static string? SanitizeFileName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        var n = Path.GetFileName(name.Replace('\\', '/'));
        n = new string(n.Where(c => !char.IsControl(c)).ToArray()).Trim();
        return n.Length == 0 ? null : n.Length > 200 ? n[..200] : n;
    }

    internal static ImportRunDto ToDto(ImportRun r, string? fileName, string? sha) =>
        new(r.Id, r.Status.ToString(), r.Direction.ToString(), fileName, sha, r.ParserVersion, r.MappingVersion,
            r.Counts.RootElement.Clone(), r.Diagnostics.RootElement.Clone(), r.DuplicateOfRunId, r.ScreenplayRevisionId, r.NarrativeVersionId,
            r.Error, r.StartedAt, r.FinishedAt);
}
