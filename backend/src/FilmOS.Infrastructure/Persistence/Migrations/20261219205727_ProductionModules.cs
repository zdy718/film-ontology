using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FilmOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductionModules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    requirement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_allocations", x => x.id);
                    table.CheckConstraint("ck_allocations_quantity", "quantity > 0");
                    table.ForeignKey(
                        name: "fk_allocation_requirementid_scoped",
                        columns: x => new { x.project_id, x.requirement_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_allocation_resourceid_scoped",
                        columns: x => new { x.project_id, x.resource_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_allocations_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "availabilities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_availabilities", x => x.id);
                    table.CheckConstraint("ck_availability_interval", "start_date <= end_date");
                    table.ForeignKey(
                        name: "fk_availabilities_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_availability_resourceid_scoped",
                        columns: x => new { x.project_id, x.resource_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "continuity_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    take_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    image_url = table.Column<string>(type: "text", nullable: true),
                    author_id = table.Column<Guid>(type: "uuid", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_continuity_notes", x => x.id);
                    table.ForeignKey(
                        name: "fk_continuity_notes_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_continuitynote_sceneid_scoped",
                        columns: x => new { x.project_id, x.scene_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_continuitynote_shotid_scoped",
                        columns: x => new { x.project_id, x.shot_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_continuitynote_takeid_scoped",
                        columns: x => new { x.project_id, x.take_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "deliverables",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    format = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    resolution = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    audio_config = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    language = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    version_label = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    destination = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    due_date = table.Column<DateOnly>(type: "date", nullable: true),
                    approved_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_deliverables", x => x.id);
                    table.ForeignKey(
                        name: "fk_deliverable_assetid_scoped",
                        columns: x => new { x.project_id, x.asset_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_deliverables_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "editorial_sequences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    narrative_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    frame_rate_numerator = table.Column<int>(type: "integer", nullable: false),
                    frame_rate_denominator = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    tracks = table.Column<string>(type: "jsonb", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_editorial_sequences", x => x.id);
                    table.CheckConstraint("ck_sequences_rate", "frame_rate_numerator > 0 AND frame_rate_denominator > 0");
                    table.ForeignKey(
                        name: "fk_editorial_sequences_editorial_sequences_parent_id",
                        column: x => x.parent_id,
                        principalTable: "editorial_sequences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_editorial_sequences_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_editorialsequence_narrativeversionid_scoped",
                        columns: x => new { x.project_id, x.narrative_version_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "media_assets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    uri = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    codec = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    resolution = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    frame_rate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    duration_frames = table.Column<long>(type: "bigint", nullable: true),
                    size_bytes = table.Column<long>(type: "bigint", nullable: true),
                    proxy_of_id = table.Column<Guid>(type: "uuid", nullable: true),
                    take_id = table.Column<Guid>(type: "uuid", nullable: true),
                    shot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    asset_version = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media_assets", x => x.id);
                    table.ForeignKey(
                        name: "fk_media_assets_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_mediaasset_proxyofid_scoped",
                        columns: x => new { x.project_id, x.proxy_of_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_mediaasset_shotid_scoped",
                        columns: x => new { x.project_id, x.shot_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_mediaasset_takeid_scoped",
                        columns: x => new { x.project_id, x.take_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "post_tasks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    assignee = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    due_date = table.Column<DateOnly>(type: "date", nullable: true),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: true),
                    shot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_post_tasks", x => x.id);
                    table.ForeignKey(
                        name: "fk_post_tasks_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_posttask_assetid_scoped",
                        columns: x => new { x.project_id, x.asset_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_posttask_sceneid_scoped",
                        columns: x => new { x.project_id, x.scene_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_posttask_shotid_scoped",
                        columns: x => new { x.project_id, x.shot_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "requirements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: true),
                    shot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    category = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    review_state = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    origin = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_requirements", x => x.id);
                    table.CheckConstraint("ck_requirements_quantity", "quantity > 0");
                    table.CheckConstraint("ck_requirements_subject", "scene_id IS NOT NULL OR shot_id IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_requirement_sceneid_scoped",
                        columns: x => new { x.project_id, x.scene_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_requirement_shotid_scoped",
                        columns: x => new { x.project_id, x.shot_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_requirements_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "resources",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    department = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    role = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    character_id = table.Column<Guid>(type: "uuid", nullable: true),
                    contact = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    rate = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resources", x => x.id);
                    table.CheckConstraint("ck_resources_rate", "rate IS NULL OR rate >= 0");
                    table.ForeignKey(
                        name: "fk_resource_characterid_scoped",
                        columns: x => new { x.project_id, x.character_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resources_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "rights_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    item = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    kind = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    licensor = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    territory = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    media = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    term_start = table.Column<DateOnly>(type: "date", nullable: true),
                    term_end = table.Column<DateOnly>(type: "date", nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    fee = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    evidence_uri = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rights_records", x => x.id);
                    table.CheckConstraint("ck_rights_term", "term_start IS NULL OR term_end IS NULL OR term_start <= term_end");
                    table.ForeignKey(
                        name: "fk_rights_records_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "schedule_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    state = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    workday_minutes = table.Column<int>(type: "integer", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_schedule_versions", x => x.id);
                    table.CheckConstraint("ck_schedule_workday", "workday_minutes > 0");
                    table.ForeignKey(
                        name: "fk_schedule_versions_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_schedule_versions_schedule_versions_parent_id",
                        column: x => x.parent_id,
                        principalTable: "schedule_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "script_drafts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    visibility = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    title_page = table.Column<string>(type: "jsonb", nullable: false),
                    base_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    scenes = table.Column<string>(type: "jsonb", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_script_drafts", x => x.id);
                    table.ForeignKey(
                        name: "fk_script_drafts_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_script_drafts_users_author_id",
                        column: x => x.author_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "shots",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: false),
                    number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    size = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    angle = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    movement = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    lens = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    purpose = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    subjects = table.Column<string>(type: "jsonb", nullable: false),
                    estimated_setup_minutes = table.Column<int>(type: "integer", nullable: true),
                    estimated_duration_seconds = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    frames = table.Column<string>(type: "jsonb", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shots", x => x.id);
                    table.CheckConstraint("ck_shots_duration", "estimated_duration_seconds IS NULL OR estimated_duration_seconds >= 0");
                    table.CheckConstraint("ck_shots_setup", "estimated_setup_minutes IS NULL OR estimated_setup_minutes >= 0");
                    table.ForeignKey(
                        name: "fk_shot_sceneid_scoped",
                        columns: x => new { x.project_id, x.scene_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_shots_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "editorial_clips",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence_id = table.Column<Guid>(type: "uuid", nullable: false),
                    track_id = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    start_frame = table.Column<long>(type: "bigint", nullable: false),
                    duration_frames = table.Column<long>(type: "bigint", nullable: false),
                    source_in_frame = table.Column<long>(type: "bigint", nullable: false),
                    source_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    source_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    label = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    text = table.Column<string>(type: "text", nullable: true),
                    intensity = table.Column<int>(type: "integer", nullable: true),
                    transition_in = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    intended_offset_frames = table.Column<int>(type: "integer", nullable: true),
                    muted = table.Column<bool>(type: "boolean", nullable: false),
                    placeholder = table.Column<bool>(type: "boolean", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_editorial_clips", x => x.id);
                    table.CheckConstraint("ck_clips_duration", "duration_frames >= 0");
                    table.CheckConstraint("ck_clips_source_in", "source_in_frame >= 0");
                    table.CheckConstraint("ck_clips_start", "start_frame >= 0");
                    table.ForeignKey(
                        name: "fk_editorial_clips_editorial_sequences_sequence_id",
                        column: x => x.sequence_id,
                        principalTable: "editorial_sequences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_editorial_clips_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_editorialclip_sourceobjectid_scoped",
                        columns: x => new { x.project_id, x.source_object_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "review_notes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    sequence_id = table.Column<Guid>(type: "uuid", nullable: true),
                    in_frame = table.Column<long>(type: "bigint", nullable: true),
                    out_frame = table.Column<long>(type: "bigint", nullable: true),
                    text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    category = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_review_notes", x => x.id);
                    table.CheckConstraint("ck_review_range", "in_frame IS NULL OR out_frame IS NULL OR in_frame <= out_frame");
                    table.ForeignKey(
                        name: "fk_review_notes_editorial_sequences_sequence_id",
                        column: x => x.sequence_id,
                        principalTable: "editorial_sequences",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_review_notes_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_reviewnote_assetid_scoped",
                        columns: x => new { x.project_id, x.asset_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "budgets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    kind = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    parent_budget_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                    contingency_percent = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    schedule_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    assumptions = table.Column<string>(type: "jsonb", nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    approved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_budgets", x => x.id);
                    table.CheckConstraint("ck_budgets_contingency", "contingency_percent >= 0 AND contingency_percent <= 100");
                    table.ForeignKey(
                        name: "fk_budgets_budgets_parent_budget_id",
                        column: x => x.parent_budget_id,
                        principalTable: "budgets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_budgets_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_budgets_schedule_versions_schedule_version_id",
                        column: x => x.schedule_version_id,
                        principalTable: "schedule_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "shooting_days",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    schedule_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    day_number = table.Column<int>(type: "integer", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    unit = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    call_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    wrap_time = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    sunrise = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    sunset = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    weather_forecast = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_shooting_days", x => x.id);
                    table.ForeignKey(
                        name: "fk_shooting_days_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_shooting_days_schedule_versions_schedule_version_id",
                        column: x => x.schedule_version_id,
                        principalTable: "schedule_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "budget_lines",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    budget_id = table.Column<Guid>(type: "uuid", nullable: false),
                    account_code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    department = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    quantity = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    unit_rate = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: true),
                    fringe_percent = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    adjustments = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    above_the_line = table.Column<bool>(type: "boolean", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_budget_lines", x => x.id);
                    table.CheckConstraint("ck_budget_lines_fringe", "fringe_percent >= 0 AND fringe_percent <= 100");
                    table.CheckConstraint("ck_budget_lines_quantity", "quantity >= 0");
                    table.CheckConstraint("ck_budget_lines_rate", "unit_rate IS NULL OR unit_rate >= 0");
                    table.ForeignKey(
                        name: "fk_budget_lines_budgets_budget_id",
                        column: x => x.budget_id,
                        principalTable: "budgets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_budget_lines_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_budgetline_resourceid_scoped",
                        columns: x => new { x.project_id, x.resource_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_budgetline_sceneid_scoped",
                        columns: x => new { x.project_id, x.scene_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "call_sheet_revisions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shooting_day_id = table.Column<Guid>(type: "uuid", nullable: false),
                    revision_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    issued_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    snapshot = table.Column<string>(type: "jsonb", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_call_sheet_revisions", x => x.id);
                    table.ForeignKey(
                        name: "fk_call_sheet_revisions_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_call_sheet_revisions_shooting_days_shooting_day_id",
                        column: x => x.shooting_day_id,
                        principalTable: "shooting_days",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "daily_reports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shooting_day_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actual_call = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    first_shot = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    lunch_start = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    wrap = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    weather = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    notes = table.Column<string>(type: "text", nullable: true),
                    incidents = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    submitted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_daily_reports", x => x.id);
                    table.ForeignKey(
                        name: "fk_daily_reports_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_daily_reports_shooting_days_shooting_day_id",
                        column: x => x.shooting_day_id,
                        principalTable: "shooting_days",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "scheduled_work",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    schedule_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shooting_day_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "C"),
                    estimated_minutes = table.Column<int>(type: "integer", nullable: true),
                    location_resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    note = table.Column<string>(type: "text", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduled_work", x => x.id);
                    table.ForeignKey(
                        name: "fk_scheduled_work_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_scheduled_work_schedule_versions_schedule_version_id",
                        column: x => x.schedule_version_id,
                        principalTable: "schedule_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_scheduled_work_shooting_days_shooting_day_id",
                        column: x => x.shooting_day_id,
                        principalTable: "shooting_days",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_scheduledwork_locationresourceid_scoped",
                        columns: x => new { x.project_id, x.location_resource_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_scheduledwork_sceneid_scoped",
                        columns: x => new { x.project_id, x.scene_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "takes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    shot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: false),
                    shooting_day_id = table.Column<Guid>(type: "uuid", nullable: true),
                    slate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    take_number = table.Column<int>(type: "integer", nullable: false),
                    camera = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    camera_roll = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    sound_roll = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    recorded_at = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    duration_seconds = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    notes = table.Column<string>(type: "text", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_takes", x => x.id);
                    table.CheckConstraint("ck_takes_number", "take_number > 0");
                    table.ForeignKey(
                        name: "fk_take_sceneid_scoped",
                        columns: x => new { x.project_id, x.scene_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_take_shotid_scoped",
                        columns: x => new { x.project_id, x.shot_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_takes_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_takes_shooting_days_shooting_day_id",
                        column: x => x.shooting_day_id,
                        principalTable: "shooting_days",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "cost_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    budget_id = table.Column<Guid>(type: "uuid", nullable: false),
                    budget_line_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    vendor = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    reference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    recorded_by = table.Column<Guid>(type: "uuid", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cost_entries", x => x.id);
                    table.CheckConstraint("ck_cost_amount", "amount >= 0");
                    table.ForeignKey(
                        name: "fk_cost_entries_budget_lines_budget_line_id",
                        column: x => x.budget_line_id,
                        principalTable: "budget_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_cost_entries_budgets_budget_id",
                        column: x => x.budget_id,
                        principalTable: "budgets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_cost_entries_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_allocations_project_id",
                table: "allocations",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_allocations_project_id_requirement_id",
                table: "allocations",
                columns: new[] { "project_id", "requirement_id" });

            migrationBuilder.CreateIndex(
                name: "ix_allocations_project_id_resource_id",
                table: "allocations",
                columns: new[] { "project_id", "resource_id" });

            migrationBuilder.CreateIndex(
                name: "ix_allocations_requirement_id_resource_id",
                table: "allocations",
                columns: new[] { "requirement_id", "resource_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_availabilities_project_id",
                table: "availabilities",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_availabilities_project_id_resource_id",
                table: "availabilities",
                columns: new[] { "project_id", "resource_id" });

            migrationBuilder.CreateIndex(
                name: "ix_availabilities_resource_id_start_date",
                table: "availabilities",
                columns: new[] { "resource_id", "start_date" });

            migrationBuilder.CreateIndex(
                name: "ix_budget_lines_budget_id_account_code",
                table: "budget_lines",
                columns: new[] { "budget_id", "account_code" });

            migrationBuilder.CreateIndex(
                name: "ix_budget_lines_project_id",
                table: "budget_lines",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_budget_lines_project_id_resource_id",
                table: "budget_lines",
                columns: new[] { "project_id", "resource_id" });

            migrationBuilder.CreateIndex(
                name: "ix_budget_lines_project_id_scene_id",
                table: "budget_lines",
                columns: new[] { "project_id", "scene_id" });

            migrationBuilder.CreateIndex(
                name: "ix_budgets_parent_budget_id",
                table: "budgets",
                column: "parent_budget_id");

            migrationBuilder.CreateIndex(
                name: "ix_budgets_project_id",
                table: "budgets",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_budgets_schedule_version_id",
                table: "budgets",
                column: "schedule_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_call_sheet_revisions_project_id",
                table: "call_sheet_revisions",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_call_sheet_revisions_shooting_day_id_revision_number",
                table: "call_sheet_revisions",
                columns: new[] { "shooting_day_id", "revision_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_continuity_notes_project_id",
                table: "continuity_notes",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_continuity_notes_project_id_scene_id",
                table: "continuity_notes",
                columns: new[] { "project_id", "scene_id" });

            migrationBuilder.CreateIndex(
                name: "ix_continuity_notes_project_id_shot_id",
                table: "continuity_notes",
                columns: new[] { "project_id", "shot_id" });

            migrationBuilder.CreateIndex(
                name: "ix_continuity_notes_project_id_take_id",
                table: "continuity_notes",
                columns: new[] { "project_id", "take_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cost_entries_budget_id_budget_line_id",
                table: "cost_entries",
                columns: new[] { "budget_id", "budget_line_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cost_entries_budget_line_id",
                table: "cost_entries",
                column: "budget_line_id");

            migrationBuilder.CreateIndex(
                name: "ix_cost_entries_project_id",
                table: "cost_entries",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_daily_reports_project_id",
                table: "daily_reports",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_daily_reports_shooting_day_id",
                table: "daily_reports",
                column: "shooting_day_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_deliverables_project_id",
                table: "deliverables",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_deliverables_project_id_asset_id",
                table: "deliverables",
                columns: new[] { "project_id", "asset_id" });

            migrationBuilder.CreateIndex(
                name: "ix_editorial_clips_project_id",
                table: "editorial_clips",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_editorial_clips_project_id_source_object_id",
                table: "editorial_clips",
                columns: new[] { "project_id", "source_object_id" });

            migrationBuilder.CreateIndex(
                name: "ix_editorial_clips_sequence_id_track_id_start_frame",
                table: "editorial_clips",
                columns: new[] { "sequence_id", "track_id", "start_frame" });

            migrationBuilder.CreateIndex(
                name: "ix_editorial_sequences_parent_id",
                table: "editorial_sequences",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "ix_editorial_sequences_project_id",
                table: "editorial_sequences",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_editorial_sequences_project_id_narrative_version_id",
                table: "editorial_sequences",
                columns: new[] { "project_id", "narrative_version_id" });

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_project_id",
                table: "media_assets",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_project_id_id",
                table: "media_assets",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_project_id_kind",
                table: "media_assets",
                columns: new[] { "project_id", "kind" });

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_project_id_proxy_of_id",
                table: "media_assets",
                columns: new[] { "project_id", "proxy_of_id" });

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_project_id_shot_id",
                table: "media_assets",
                columns: new[] { "project_id", "shot_id" });

            migrationBuilder.CreateIndex(
                name: "ix_media_assets_project_id_take_id",
                table: "media_assets",
                columns: new[] { "project_id", "take_id" });

            migrationBuilder.CreateIndex(
                name: "ix_post_tasks_project_id",
                table: "post_tasks",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_post_tasks_project_id_asset_id",
                table: "post_tasks",
                columns: new[] { "project_id", "asset_id" });

            migrationBuilder.CreateIndex(
                name: "ix_post_tasks_project_id_scene_id",
                table: "post_tasks",
                columns: new[] { "project_id", "scene_id" });

            migrationBuilder.CreateIndex(
                name: "ix_post_tasks_project_id_shot_id",
                table: "post_tasks",
                columns: new[] { "project_id", "shot_id" });

            migrationBuilder.CreateIndex(
                name: "ix_post_tasks_project_id_status",
                table: "post_tasks",
                columns: new[] { "project_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_requirements_project_id",
                table: "requirements",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_requirements_project_id_id",
                table: "requirements",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_requirements_project_id_scene_id",
                table: "requirements",
                columns: new[] { "project_id", "scene_id" });

            migrationBuilder.CreateIndex(
                name: "ix_requirements_project_id_shot_id",
                table: "requirements",
                columns: new[] { "project_id", "shot_id" });

            migrationBuilder.CreateIndex(
                name: "ix_resources_project_id",
                table: "resources",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_resources_project_id_category",
                table: "resources",
                columns: new[] { "project_id", "category" });

            migrationBuilder.CreateIndex(
                name: "ix_resources_project_id_character_id",
                table: "resources",
                columns: new[] { "project_id", "character_id" });

            migrationBuilder.CreateIndex(
                name: "ix_resources_project_id_id",
                table: "resources",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_review_notes_project_id",
                table: "review_notes",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_notes_project_id_asset_id",
                table: "review_notes",
                columns: new[] { "project_id", "asset_id" });

            migrationBuilder.CreateIndex(
                name: "ix_review_notes_sequence_id",
                table: "review_notes",
                column: "sequence_id");

            migrationBuilder.CreateIndex(
                name: "ix_rights_records_project_id",
                table: "rights_records",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_schedule_versions_parent_id",
                table: "schedule_versions",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "ix_schedule_versions_project_id",
                table: "schedule_versions",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_work_project_id",
                table: "scheduled_work",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_work_project_id_location_resource_id",
                table: "scheduled_work",
                columns: new[] { "project_id", "location_resource_id" });

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_work_project_id_scene_id",
                table: "scheduled_work",
                columns: new[] { "project_id", "scene_id" });

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_work_schedule_version_id",
                table: "scheduled_work",
                column: "schedule_version_id");

            migrationBuilder.CreateIndex(
                name: "ix_scheduled_work_shooting_day_id_order_key",
                table: "scheduled_work",
                columns: new[] { "shooting_day_id", "order_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_script_drafts_author_id",
                table: "script_drafts",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "ix_script_drafts_project_id",
                table: "script_drafts",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_script_drafts_project_id_author_id",
                table: "script_drafts",
                columns: new[] { "project_id", "author_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_shooting_days_project_id",
                table: "shooting_days",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_shooting_days_schedule_version_id_day_number",
                table: "shooting_days",
                columns: new[] { "schedule_version_id", "day_number" });

            migrationBuilder.CreateIndex(
                name: "ix_shots_project_id",
                table: "shots",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_shots_project_id_id",
                table: "shots",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_shots_project_id_scene_id",
                table: "shots",
                columns: new[] { "project_id", "scene_id" });

            migrationBuilder.CreateIndex(
                name: "ix_shots_scene_id_ordinal",
                table: "shots",
                columns: new[] { "scene_id", "ordinal" });

            migrationBuilder.CreateIndex(
                name: "ix_takes_project_id",
                table: "takes",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_takes_project_id_id",
                table: "takes",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_takes_project_id_scene_id",
                table: "takes",
                columns: new[] { "project_id", "scene_id" });

            migrationBuilder.CreateIndex(
                name: "ix_takes_project_id_shot_id",
                table: "takes",
                columns: new[] { "project_id", "shot_id" });

            migrationBuilder.CreateIndex(
                name: "ix_takes_shooting_day_id",
                table: "takes",
                column: "shooting_day_id");

            migrationBuilder.CreateIndex(
                name: "ix_takes_shot_id_camera_take_number",
                table: "takes",
                columns: new[] { "shot_id", "camera", "take_number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "allocations");

            migrationBuilder.DropTable(
                name: "availabilities");

            migrationBuilder.DropTable(
                name: "call_sheet_revisions");

            migrationBuilder.DropTable(
                name: "continuity_notes");

            migrationBuilder.DropTable(
                name: "cost_entries");

            migrationBuilder.DropTable(
                name: "daily_reports");

            migrationBuilder.DropTable(
                name: "deliverables");

            migrationBuilder.DropTable(
                name: "editorial_clips");

            migrationBuilder.DropTable(
                name: "media_assets");

            migrationBuilder.DropTable(
                name: "post_tasks");

            migrationBuilder.DropTable(
                name: "requirements");

            migrationBuilder.DropTable(
                name: "resources");

            migrationBuilder.DropTable(
                name: "review_notes");

            migrationBuilder.DropTable(
                name: "rights_records");

            migrationBuilder.DropTable(
                name: "scheduled_work");

            migrationBuilder.DropTable(
                name: "script_drafts");

            migrationBuilder.DropTable(
                name: "shots");

            migrationBuilder.DropTable(
                name: "takes");

            migrationBuilder.DropTable(
                name: "budget_lines");

            migrationBuilder.DropTable(
                name: "editorial_sequences");

            migrationBuilder.DropTable(
                name: "shooting_days");

            migrationBuilder.DropTable(
                name: "budgets");

            migrationBuilder.DropTable(
                name: "schedule_versions");
        }
    }
}
