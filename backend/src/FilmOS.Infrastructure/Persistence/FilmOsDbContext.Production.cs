using FilmOS.Ontology.Model;
using FilmOS.Production;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FilmOS.Infrastructure.Persistence;

/// <summary>Persistence for Screenwriter, Director's Studio, PreCut, Planner, Budget, Set Operations and Post Studio.</summary>
public sealed partial class FilmOsDbContext
{
    public DbSet<ScriptDraft> ScriptDrafts => Set<ScriptDraft>();
    public DbSet<Shot> Shots => Set<Shot>();
    public DbSet<EditorialSequence> EditorialSequences => Set<EditorialSequence>();
    public DbSet<EditorialClip> EditorialClips => Set<EditorialClip>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<Requirement> Requirements => Set<Requirement>();
    public DbSet<Allocation> Allocations => Set<Allocation>();
    public DbSet<Availability> Availabilities => Set<Availability>();
    public DbSet<ScheduleVersion> ScheduleVersions => Set<ScheduleVersion>();
    public DbSet<ShootingDay> ShootingDays => Set<ShootingDay>();
    public DbSet<ScheduledWork> ScheduledWorks => Set<ScheduledWork>();
    public DbSet<CallSheetRevision> CallSheets => Set<CallSheetRevision>();
    public DbSet<Budget> Budgets => Set<Budget>();
    public DbSet<BudgetLine> BudgetLines => Set<BudgetLine>();
    public DbSet<CostEntry> CostEntries => Set<CostEntry>();
    public DbSet<DailyReport> DailyReports => Set<DailyReport>();
    public DbSet<Take> Takes => Set<Take>();
    public DbSet<ContinuityNote> ContinuityNotes => Set<ContinuityNote>();
    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();
    public DbSet<ReviewNote> ReviewNotes => Set<ReviewNote>();
    public DbSet<PostTask> PostTasks => Set<PostTask>();
    public DbSet<Deliverable> Deliverables => Set<Deliverable>();
    public DbSet<RightsRecord> RightsRecords => Set<RightsRecord>();

    private static void ConfigureProduction(ModelBuilder m)
    {
        // ---------- Screenwriter ----------
        Record<ScriptDraft>(m, "script_drafts", e =>
        {
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.TitlePage).HasJson();
            e.Property(x => x.Scenes).HasJson();
            e.HasIndex(x => new { x.ProjectId, x.AuthorId }).IsUnique();
            e.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Director's Studio ----------
        Registered<Shot>(m, "shots", e =>
        {
            e.Property(x => x.Number).HasMaxLength(16);
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Size).HasMaxLength(16);
            e.Property(x => x.Angle).HasMaxLength(64);
            e.Property(x => x.Movement).HasMaxLength(64);
            e.Property(x => x.Lens).HasMaxLength(32);
            e.Property(x => x.Purpose).HasMaxLength(32);
            e.Property(x => x.Subjects).HasJson();
            e.Property(x => x.Frames).HasJson();
            SameProject(e, nameof(Shot.SceneId));
            e.HasIndex(x => new { x.SceneId, x.Ordinal });
            e.ToTable("shots", t =>
            {
                t.HasCheckConstraint("ck_shots_setup", "estimated_setup_minutes IS NULL OR estimated_setup_minutes >= 0");
                t.HasCheckConstraint("ck_shots_duration", "estimated_duration_seconds IS NULL OR estimated_duration_seconds >= 0");
            });
        });

        // ---------- PreCut ----------
        Record<EditorialSequence>(m, "editorial_sequences", e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Tracks).HasJson();
            SameProject(e, nameof(EditorialSequence.NarrativeVersionId));
            e.HasOne<EditorialSequence>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.SetNull);
            e.ToTable("editorial_sequences", t => t.HasCheckConstraint("ck_sequences_rate", "frame_rate_numerator > 0 AND frame_rate_denominator > 0"));
        });
        Record<EditorialClip>(m, "editorial_clips", e =>
        {
            e.Property(x => x.TrackId).HasMaxLength(32);
            e.Property(x => x.Label).HasMaxLength(300);
            e.Property(x => x.SourceType).HasMaxLength(32);
            e.Property(x => x.TransitionIn).HasMaxLength(64);
            e.HasOne<EditorialSequence>().WithMany().HasForeignKey(x => x.SequenceId).OnDelete(DeleteBehavior.Cascade);
            SameProject(e, nameof(EditorialClip.SourceObjectId));
            e.HasIndex(x => new { x.SequenceId, x.TrackId, x.StartFrame });
            e.ToTable("editorial_clips", t =>
            {
                t.HasCheckConstraint("ck_clips_start", "start_frame >= 0");
                t.HasCheckConstraint("ck_clips_duration", "duration_frames >= 0");
                t.HasCheckConstraint("ck_clips_source_in", "source_in_frame >= 0");
            });
        });

        // ---------- Production Planner ----------
        Registered<Resource>(m, "resources", e =>
        {
            e.Property(x => x.Name).HasMaxLength(300);
            e.Property(x => x.Department).HasMaxLength(100);
            e.Property(x => x.Role).HasMaxLength(200);
            e.Property(x => x.Contact).HasMaxLength(500);
            e.Property(x => x.Address).HasMaxLength(500);
            e.Property(x => x.Unit).HasMaxLength(32);
            e.Property(x => x.Currency).HasMaxLength(3);
            SameProject(e, nameof(Resource.CharacterId));
            e.HasIndex(x => new { x.ProjectId, x.Category });
            e.ToTable("resources", t => t.HasCheckConstraint("ck_resources_rate", "rate IS NULL OR rate >= 0"));
        });
        Registered<Requirement>(m, "requirements", e =>
        {
            e.Property(x => x.Name).HasMaxLength(300);
            SameProject(e, nameof(Requirement.SceneId));
            SameProject(e, nameof(Requirement.ShotId));
            e.HasIndex(x => new { x.ProjectId, x.SceneId });
            e.ToTable("requirements", t =>
            {
                t.HasCheckConstraint("ck_requirements_quantity", "quantity > 0");
                t.HasCheckConstraint("ck_requirements_subject", "scene_id IS NOT NULL OR shot_id IS NOT NULL");
            });
        });
        Record<Allocation>(m, "allocations", e =>
        {
            SameProject(e, nameof(Allocation.RequirementId));
            SameProject(e, nameof(Allocation.ResourceId));
            e.HasIndex(x => new { x.RequirementId, x.ResourceId }).IsUnique();
            e.ToTable("allocations", t => t.HasCheckConstraint("ck_allocations_quantity", "quantity > 0"));
        });
        Record<Availability>(m, "availabilities", e =>
        {
            e.Property(x => x.Reason).HasMaxLength(500);
            SameProject(e, nameof(Availability.ResourceId));
            e.HasIndex(x => new { x.ResourceId, x.StartDate });
            e.ToTable("availabilities", t => t.HasCheckConstraint("ck_availability_interval", "start_date <= end_date"));
        });
        Record<ScheduleVersion>(m, "schedule_versions", e =>
        {
            e.Property(x => x.Label).HasMaxLength(200);
            e.HasOne<ScheduleVersion>().WithMany().HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.SetNull);
            e.ToTable("schedule_versions", t => t.HasCheckConstraint("ck_schedule_workday", "workday_minutes > 0"));
        });
        Record<ShootingDay>(m, "shooting_days", e =>
        {
            e.Property(x => x.Unit).HasMaxLength(48);
            e.Property(x => x.Sunrise).HasMaxLength(16);
            e.Property(x => x.Sunset).HasMaxLength(16);
            e.Property(x => x.WeatherForecast).HasMaxLength(200);
            e.HasOne<ScheduleVersion>().WithMany().HasForeignKey(x => x.ScheduleVersionId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ScheduleVersionId, x.DayNumber });
        });
        Record<ScheduledWork>(m, "scheduled_work", e =>
        {
            e.Property(x => x.OrderKey).HasMaxLength(128).UseCollation("C");
            e.HasOne<ScheduleVersion>().WithMany().HasForeignKey(x => x.ScheduleVersionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<ShootingDay>().WithMany().HasForeignKey(x => x.ShootingDayId).OnDelete(DeleteBehavior.Cascade);
            SameProject(e, nameof(ScheduledWork.SceneId));
            SameProject(e, nameof(ScheduledWork.LocationResourceId));
            e.HasIndex(x => new { x.ShootingDayId, x.OrderKey }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.SceneId });
        });
        Record<CallSheetRevision>(m, "call_sheet_revisions", e =>
        {
            e.Property(x => x.Snapshot).HasColumnType("jsonb");
            e.HasOne<ShootingDay>().WithMany().HasForeignKey(x => x.ShootingDayId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.ShootingDayId, x.RevisionNumber }).IsUnique();
        });

        // ---------- Budget Manager ----------
        Record<Budget>(m, "budgets", e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Currency).HasMaxLength(3).IsFixedLength();
            e.Property(x => x.Assumptions).HasJson();
            e.HasOne<Budget>().WithMany().HasForeignKey(x => x.ParentBudgetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ScheduleVersion>().WithMany().HasForeignKey(x => x.ScheduleVersionId).OnDelete(DeleteBehavior.SetNull);
            e.ToTable("budgets", t => t.HasCheckConstraint("ck_budgets_contingency", "contingency_percent >= 0 AND contingency_percent <= 100"));
        });
        Record<BudgetLine>(m, "budget_lines", e =>
        {
            e.Property(x => x.AccountCode).HasMaxLength(16);
            e.Property(x => x.Department).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Unit).HasMaxLength(32);
            e.Property(x => x.Source).HasMaxLength(200);
            e.HasOne<Budget>().WithMany().HasForeignKey(x => x.BudgetId).OnDelete(DeleteBehavior.Cascade);
            SameProject(e, nameof(BudgetLine.ResourceId));
            SameProject(e, nameof(BudgetLine.SceneId));
            e.HasIndex(x => new { x.BudgetId, x.AccountCode });
            e.ToTable("budget_lines", t =>
            {
                t.HasCheckConstraint("ck_budget_lines_quantity", "quantity >= 0");
                t.HasCheckConstraint("ck_budget_lines_rate", "unit_rate IS NULL OR unit_rate >= 0");
                t.HasCheckConstraint("ck_budget_lines_fringe", "fringe_percent >= 0 AND fringe_percent <= 100");
            });
        });
        Record<CostEntry>(m, "cost_entries", e =>
        {
            e.Property(x => x.Vendor).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Reference).HasMaxLength(100);
            e.HasOne<Budget>().WithMany().HasForeignKey(x => x.BudgetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<BudgetLine>().WithMany().HasForeignKey(x => x.BudgetLineId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.BudgetId, x.BudgetLineId });
            e.ToTable("cost_entries", t => t.HasCheckConstraint("ck_cost_amount", "amount >= 0"));
        });

        // ---------- Set Operations ----------
        Record<DailyReport>(m, "daily_reports", e =>
        {
            e.Property(x => x.Weather).HasMaxLength(200);
            e.HasOne<ShootingDay>().WithMany().HasForeignKey(x => x.ShootingDayId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => x.ShootingDayId).IsUnique();
        });
        Registered<Take>(m, "takes", e =>
        {
            e.Property(x => x.Slate).HasMaxLength(16);
            e.Property(x => x.Camera).HasMaxLength(8);
            e.Property(x => x.CameraRoll).HasMaxLength(16);
            e.Property(x => x.SoundRoll).HasMaxLength(16);
            SameProject(e, nameof(Take.ShotId));
            SameProject(e, nameof(Take.SceneId));
            e.HasOne<ShootingDay>().WithMany().HasForeignKey(x => x.ShootingDayId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.ShotId, x.Camera, x.TakeNumber }).IsUnique();
            e.ToTable("takes", t => t.HasCheckConstraint("ck_takes_number", "take_number > 0"));
        });
        Record<ContinuityNote>(m, "continuity_notes", e =>
        {
            e.Property(x => x.Text).HasMaxLength(4000);
            SameProject(e, nameof(ContinuityNote.SceneId));
            SameProject(e, nameof(ContinuityNote.ShotId));
            SameProject(e, nameof(ContinuityNote.TakeId));
            e.HasIndex(x => new { x.ProjectId, x.SceneId });
        });

        // ---------- Post Studio ----------
        Registered<MediaAsset>(m, "media_assets", e =>
        {
            e.Property(x => x.Name).HasMaxLength(300);
            e.Property(x => x.Uri).HasMaxLength(2000);
            e.Property(x => x.Checksum).HasMaxLength(128);
            e.Property(x => x.Codec).HasMaxLength(64);
            e.Property(x => x.Resolution).HasMaxLength(32);
            e.Property(x => x.FrameRate).HasMaxLength(16);
            SameProject(e, nameof(MediaAsset.ProxyOfId));
            SameProject(e, nameof(MediaAsset.TakeId));
            SameProject(e, nameof(MediaAsset.ShotId));
            e.HasIndex(x => new { x.ProjectId, x.Kind });
        });
        Record<ReviewNote>(m, "review_notes", e =>
        {
            e.Property(x => x.Text).HasMaxLength(4000);
            e.Property(x => x.Category).HasMaxLength(48);
            SameProject(e, nameof(ReviewNote.AssetId));
            e.HasOne<EditorialSequence>().WithMany().HasForeignKey(x => x.SequenceId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable("review_notes", t => t.HasCheckConstraint("ck_review_range", "in_frame IS NULL OR out_frame IS NULL OR in_frame <= out_frame"));
        });
        Record<PostTask>(m, "post_tasks", e =>
        {
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.Assignee).HasMaxLength(200);
            SameProject(e, nameof(PostTask.SceneId));
            SameProject(e, nameof(PostTask.ShotId));
            SameProject(e, nameof(PostTask.AssetId));
            e.HasIndex(x => new { x.ProjectId, x.Status });
        });
        Record<Deliverable>(m, "deliverables", e =>
        {
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Format).HasMaxLength(200);
            e.Property(x => x.Resolution).HasMaxLength(32);
            e.Property(x => x.AudioConfig).HasMaxLength(64);
            e.Property(x => x.Language).HasMaxLength(32);
            e.Property(x => x.VersionLabel).HasMaxLength(64);
            e.Property(x => x.Destination).HasMaxLength(200);
            e.Property(x => x.Checksum).HasMaxLength(128);
            e.Property(x => x.ApprovedBy).HasMaxLength(200);
            SameProject(e, nameof(Deliverable.AssetId));
        });
        Record<RightsRecord>(m, "rights_records", e =>
        {
            e.Property(x => x.Item).HasMaxLength(300);
            e.Property(x => x.Kind).HasMaxLength(64);
            e.Property(x => x.Licensor).HasMaxLength(200);
            e.Property(x => x.Territory).HasMaxLength(200);
            e.Property(x => x.Media).HasMaxLength(200);
            e.Property(x => x.EvidenceUri).HasMaxLength(2000);
            e.ToTable("rights_records", t => t.HasCheckConstraint("ck_rights_term", "term_start IS NULL OR term_end IS NULL OR term_start <= term_end"));
        });
    }

    private static void Record<T>(ModelBuilder m, string table, Action<EntityTypeBuilder<T>> configure) where T : ProjectRecord
    {
        m.Entity<T>(e =>
        {
            e.ToTable(table);
            e.HasKey(x => x.Id);
            e.Property(x => x.Version).IsConcurrencyToken();
            e.HasOne<Project>().WithMany().HasForeignKey(x => x.ProjectId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ProjectId);
            configure(e);
        });
    }

    /// <summary>Same-project reference via (project_id, fk) → ontology_objects, for any project-scoped table.</summary>
    private static void SameProject<T>(EntityTypeBuilder<T> e, string fk) where T : class
    {
        e.HasOne<OntologyObject>().WithMany().HasForeignKey("ProjectId", fk)
            .HasPrincipalKey(nameof(OntologyObject.ProjectId), nameof(OntologyObject.Id))
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName($"fk_{typeof(T).Name.ToLowerInvariant()}_{fk.ToLowerInvariant()}_scoped");
    }
}
