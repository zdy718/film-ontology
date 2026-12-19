using System.Text.Json;
using FilmOS.Integrations.Model;
using FilmOS.Narrative;
using FilmOS.Ontology.Kernel;
using FilmOS.Ontology.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FilmOS.Infrastructure.Persistence;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public sealed partial class FilmOsDbContext(DbContextOptions<FilmOsDbContext> options, IClock clock) : DbContext(options)
{
    // Kernel
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<OntologyObject> OntologyObjects => Set<OntologyObject>();
    public DbSet<Relation> Relations => Set<Relation>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    // Narrative
    public DbSet<Idea> Ideas => Set<Idea>();
    public DbSet<StoryEvent> StoryEvents => Set<StoryEvent>();
    public DbSet<Scene> Scenes => Set<Scene>();
    public DbSet<Character> Characters => Set<Character>();
    public DbSet<Sequence> Sequences => Set<Sequence>();
    public DbSet<NarrativeVersion> NarrativeVersions => Set<NarrativeVersion>();
    public DbSet<NarrativeItem> NarrativeItems => Set<NarrativeItem>();
    public DbSet<CanvasLayout> CanvasLayouts => Set<CanvasLayout>();
    public DbSet<ScreenplayRevision> ScreenplayRevisions => Set<ScreenplayRevision>();
    public DbSet<SceneRevision> SceneRevisions => Set<SceneRevision>();

    // Integrations
    public DbSet<Connection> Connections => Set<Connection>();
    public DbSet<SourceArtifact> SourceArtifacts => Set<SourceArtifact>();
    public DbSet<ImportRun> ImportRuns => Set<ImportRun>();
    public DbSet<ExternalObjectBinding> ExternalBindings => Set<ExternalObjectBinding>();
    public DbSet<ObjectProvenance> Provenance => Set<ObjectProvenance>();
    public DbSet<ReconciliationCase> ReconciliationCases => Set<ReconciliationCase>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        b.Properties<Enum>().HaveConversion<string>().HaveMaxLength(48);
        b.Properties<decimal>().HavePrecision(19, 4);
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        // ---------- Kernel ----------
        m.Entity<UserAccount>(e =>
        {
            e.ToTable("users");
            e.Property(x => x.DisplayName).HasMaxLength(200);
            e.Property(x => x.Email).HasMaxLength(320);
            e.HasIndex(x => x.Email).IsUnique();
        });

        m.Entity<Project>(e =>
        {
            e.ToTable("projects", t =>
            {
                t.HasCheckConstraint("ck_projects_frame_rate", "frame_rate_numerator > 0 AND frame_rate_denominator > 0");
            });
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Format).HasMaxLength(48);
            e.Property(x => x.TimeZone).HasMaxLength(64);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<ProjectMember>(e =>
        {
            e.ToTable("project_members");
            e.HasKey(x => new { x.ProjectId, x.UserId });
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.UserId);
        });

        m.Entity<OntologyObject>(e =>
        {
            e.ToTable("ontology_objects");
            e.HasKey(x => new { x.ProjectId, x.Id });
            e.HasIndex(x => x.Id).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.ObjectType });
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<Relation>(e =>
        {
            e.ToTable("relations", t =>
            {
                t.HasCheckConstraint("ck_relations_no_self", "source_id <> target_id");
                t.HasCheckConstraint("ck_relations_confidence", "confidence IS NULL OR (confidence >= 0 AND confidence <= 1)");
            });
            e.Property(x => x.Type).HasMaxLength(64);
            e.Property(x => x.Note).HasMaxLength(2000);
            e.Property(x => x.Version).IsConcurrencyToken();
            // ADR-0002: both endpoints must be registered in the SAME project. The DB enforces it.
            e.HasOne<OntologyObject>().WithMany().HasForeignKey(x => new { x.ProjectId, x.SourceId })
                .HasPrincipalKey(o => new { o.ProjectId, o.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OntologyObject>().WithMany().HasForeignKey(x => new { x.ProjectId, x.TargetId })
                .HasPrincipalKey(o => new { o.ProjectId, o.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProjectId, x.Type });
            e.HasIndex(x => new { x.ProjectId, x.SourceId });
            e.HasIndex(x => new { x.ProjectId, x.TargetId });
            e.HasIndex(x => new { x.ProjectId, x.Type, x.SourceId, x.TargetId, x.NarrativeVersionId })
                .IsUnique().HasFilter("status IN ('Asserted','Proposed')").AreNullsDistinct(false);
        });

        m.Entity<AuditEntry>(e =>
        {
            e.ToTable("audit_log");
            e.Property(x => x.Action).HasMaxLength(96);
            e.Property(x => x.ObjectType).HasMaxLength(48);
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.HasIndex(x => new { x.ProjectId, x.At });
            e.HasIndex(x => x.ObjectId);
        });

        m.Entity<OutboxMessage>(e =>
        {
            e.ToTable("outbox_messages");
            e.Property(x => x.EventType).HasMaxLength(96);
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.HasIndex(x => x.OccurredAt).HasFilter("processed_at IS NULL").HasDatabaseName("ix_outbox_pending");
            e.HasIndex(x => new { x.ProjectId, x.OccurredAt });
        });

        m.Entity<IdempotencyRecord>(e =>
        {
            e.ToTable("idempotency_records");
            e.HasKey(x => new { x.ProjectId, x.ActorId, x.Key });
            e.Property(x => x.Key).HasMaxLength(128);
            e.Property(x => x.Operation).HasMaxLength(96);
        });

        // ---------- Narrative ----------
        Registered<Idea>(m, "ideas", e =>
        {
            e.Property(x => x.Title).HasMaxLength(500);
            e.Property(x => x.KindSuggestion).HasMaxLength(48);
            e.Property(x => x.Color).HasMaxLength(32);
            e.HasIndex(x => new { x.ProjectId, x.Status });
        });
        Registered<StoryEvent>(m, "story_events", e =>
        {
            e.ToTable("story_events", t => t.HasCheckConstraint("ck_story_events_interval", "earliest IS NULL OR latest IS NULL OR earliest <= latest"));
            e.Property(x => x.Title).HasMaxLength(500);
            e.Property(x => x.EarliestLabel).HasMaxLength(200);
            e.Property(x => x.LatestLabel).HasMaxLength(200);
            e.Property(x => x.ChronologyKey).HasMaxLength(128).UseCollation("C");
            e.Property(x => x.Color).HasMaxLength(32);
            e.HasIndex(x => new { x.ProjectId, x.ChronologyKey });
        });
        Registered<Scene>(m, "scenes", e =>
        {
            e.Property(x => x.Title).HasMaxLength(500);
            e.Property(x => x.Heading).HasMaxLength(500);
            e.Property(x => x.Setting).HasMaxLength(16);
            e.Property(x => x.LocationName).HasMaxLength(300);
            e.Property(x => x.TimeOfDay).HasMaxLength(100);
            e.Property(x => x.SceneNumber).HasMaxLength(16);
            e.Property(x => x.ContentFingerprint).HasMaxLength(64);
            e.Property(x => x.Color).HasMaxLength(32);
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => new { x.ProjectId, x.ContentFingerprint });
            e.ToTable("scenes", t => t.HasCheckConstraint("ck_scenes_duration", "estimated_duration_seconds IS NULL OR estimated_duration_seconds >= 0"));
        });
        Registered<Character>(m, "characters", e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.HasIndex(x => new { x.ProjectId, x.Name });
        });
        Registered<Sequence>(m, "sequences", e =>
        {
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Color).HasMaxLength(32);
            ScopedRef(e, x => x.ParentId);
        });
        Registered<NarrativeVersion>(m, "narrative_versions", e =>
        {
            e.Property(x => x.Label).HasMaxLength(200);
            ScopedRef(e, x => x.ParentId);
        });
        Registered<NarrativeItem>(m, "narrative_items", e =>
        {
            e.Property(x => x.OrderKey).HasMaxLength(128).UseCollation("C");
            e.Property(x => x.Label).HasMaxLength(300);
            e.HasIndex(x => new { x.NarrativeVersionId, x.OrderKey }).IsUnique();
            ScopedRef(e, x => x.NarrativeVersionId);
            ScopedRef(e, x => x.SceneId);
            ScopedRef(e, x => x.EventId);
            ScopedRef(e, x => x.IdeaId);
            ScopedRef(e, x => x.SequenceId);
            e.HasIndex(x => new { x.ProjectId, x.SceneId });
            e.ToTable("narrative_items", t =>
            {
                t.HasCheckConstraint("ck_narrative_items_subject", "scene_id IS NOT NULL OR event_id IS NOT NULL OR idea_id IS NOT NULL OR label IS NOT NULL");
                t.HasCheckConstraint("ck_narrative_items_duration", "estimated_duration_seconds IS NULL OR estimated_duration_seconds >= 0");
            });
        });
        Registered<ScreenplayRevision>(m, "screenplay_revisions", e =>
        {
            e.Property(x => x.Label).HasMaxLength(200);
            e.Property(x => x.Checksum).HasMaxLength(64);
            e.Property(x => x.TitlePage).HasJson();
            ScopedRef(e, x => x.ParentId);
        });

        m.Entity<CanvasLayout>(e =>
        {
            e.ToTable("canvas_layouts");
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Nodes).HasJson();
            e.Property(x => x.Frames).HasJson();
            e.Property(x => x.Viewport).HasJson();
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ProjectId, x.OwnerId, x.Name }).IsUnique().AreNullsDistinct(false);
        });

        m.Entity<SceneRevision>(e =>
        {
            e.ToTable("scene_revisions");
            e.Property(x => x.Heading).HasMaxLength(500);
            e.Property(x => x.Fingerprint).HasMaxLength(64);
            e.Property(x => x.Blocks).HasJson();
            e.HasOne<Scene>().WithMany().HasForeignKey(x => x.SceneId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ScreenplayRevision>().WithMany().HasForeignKey(x => x.ScreenplayRevisionId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ScreenplayRevisionId, x.Ordinal }).IsUnique();
            e.HasIndex(x => new { x.SceneId, x.CreatedAt });
            e.HasIndex(x => new { x.ProjectId, x.Fingerprint });
        });

        // ---------- Integrations ----------
        m.Entity<Connection>(e =>
        {
            e.ToTable("connections");
            e.Property(x => x.ConnectorType).HasMaxLength(64);
            e.Property(x => x.ConnectorVersion).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProjectId, x.ConnectorType, x.Name }).IsUnique();
        });

        m.Entity<SourceArtifact>(e =>
        {
            e.ToTable("source_artifacts", t => t.HasCheckConstraint("ck_source_artifacts_size", "size_bytes >= 0"));
            e.Property(x => x.Sha256).HasMaxLength(64);
            e.Property(x => x.MediaType).HasMaxLength(128);
            e.Property(x => x.FileName).HasMaxLength(500);
            e.Property(x => x.RetentionPolicy).HasMaxLength(64);
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProjectId, x.Sha256 }).IsUnique();
        });

        m.Entity<ImportRun>(e =>
        {
            e.ToTable("import_runs");
            e.Property(x => x.ParserVersion).HasMaxLength(64);
            e.Property(x => x.MappingVersion).HasMaxLength(64);
            e.Property(x => x.Trigger).HasMaxLength(32);
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<SourceArtifact>().WithMany().HasForeignKey(x => x.SourceArtifactId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProjectId, x.StartedAt });
        });

        m.Entity<ExternalObjectBinding>(e =>
        {
            e.ToTable("external_object_bindings");
            e.Property(x => x.ExternalProjectKey).HasMaxLength(300);
            e.Property(x => x.ExternalId).HasMaxLength(300);
            e.Property(x => x.SourceRevision).HasMaxLength(128);
            e.Property(x => x.LastSeenHash).HasMaxLength(64);
            e.HasOne<Connection>().WithMany().HasForeignKey(x => x.ConnectionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<OntologyObject>().WithMany().HasForeignKey(x => new { x.ProjectId, x.CanonicalId })
                .HasPrincipalKey(o => new { o.ProjectId, o.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ConnectionId, x.ExternalProjectKey, x.ObjectType, x.ExternalId }).IsUnique();
            e.HasIndex(x => x.CanonicalId);
        });

        m.Entity<ObjectProvenance>(e =>
        {
            e.ToTable("object_provenance");
            e.Property(x => x.ArtifactSha256).HasMaxLength(64);
            e.Property(x => x.SourceRevision).HasMaxLength(128);
            e.Property(x => x.ParserVersion).HasMaxLength(64);
            e.Property(x => x.MappingVersion).HasMaxLength(64);
            e.Property(x => x.MatchMethod).HasMaxLength(32);
            e.HasOne<OntologyObject>().WithMany().HasForeignKey(x => new { x.ProjectId, x.ObjectId })
                .HasPrincipalKey(o => new { o.ProjectId, o.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ImportRun>().WithMany().HasForeignKey(x => x.ImportRunId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProjectId, x.ObjectId, x.RecordedAt });
        });

        m.Entity<ReconciliationCase>(e =>
        {
            e.ToTable("reconciliation_cases");
            e.Property(x => x.SourceLabel).HasMaxLength(500);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<ImportRun>().WithMany().HasForeignKey(x => x.ImportRunId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.ProjectId, x.Status });
        });

        ConfigureProduction(m);
    }

    /// <summary>Typed ontology table whose (project_id, id) must exist in ontology_objects.</summary>
    private static void Registered<T>(ModelBuilder m, string table, Action<EntityTypeBuilder<T>> configure) where T : OntologyEntity
    {
        m.Entity<T>(e =>
        {
            e.ToTable(table);
            e.HasKey(x => x.Id);
            e.Ignore(x => x.ObjectType);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<OntologyObject>().WithOne().HasForeignKey<T>(x => new { x.ProjectId, x.Id })
                .HasPrincipalKey<OntologyObject>(o => new { o.ProjectId, o.Id }).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ProjectId);
            configure(e);
        });
    }

    /// <summary>Nullable same-project reference via (project_id, fk) → ontology_objects.</summary>
    private static void ScopedRef<T>(EntityTypeBuilder<T> e, System.Linq.Expressions.Expression<Func<T, Guid?>> fk) where T : OntologyEntity
    {
        var body = fk.Body is System.Linq.Expressions.UnaryExpression u ? u.Operand : fk.Body;
        var name = ((System.Linq.Expressions.MemberExpression)body).Member.Name;
        e.HasOne<OntologyObject>().WithMany().HasForeignKey(nameof(OntologyEntity.ProjectId), name)
            .HasPrincipalKey(nameof(OntologyObject.ProjectId), nameof(OntologyObject.Id))
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName($"fk_{typeof(T).Name.ToLowerInvariant()}_{name.ToLowerInvariant()}_scoped");
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Stamp();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default)
    {
        Stamp();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct);
    }

    /// <summary>Timestamps plus optimistic version increments (ADR-0003).</summary>
    private void Stamp()
    {
        var now = clock.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity is ITimestamped t) { t.CreatedAt = now; t.UpdatedAt = now; }
                if (entry.Entity is OntologyObject o && o.CreatedAt == default) o.CreatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                if (entry.Entity is ITimestamped t) t.UpdatedAt = now;
                if (entry.Entity is IVersioned)
                {
                    var prop = entry.Property(nameof(IVersioned.Version));
                    prop.CurrentValue = (long)prop.OriginalValue! + 1;
                }
            }
        }
    }
}

internal static class JsonColumnExtensions
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static PropertyBuilder<T> HasJson<T>(this PropertyBuilder<T> p)
    {
        p.HasConversion(
                v => JsonSerializer.Serialize(v, Options),
                v => JsonSerializer.Deserialize<T>(v, Options)!,
                new ValueComparer<T>(
                    (a, b) => JsonSerializer.Serialize(a, Options) == JsonSerializer.Serialize(b, Options),
                    v => JsonSerializer.Serialize(v, Options).GetHashCode(),
                    v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, Options), Options)!))
            .HasColumnType("jsonb");
        return p;
    }
}
