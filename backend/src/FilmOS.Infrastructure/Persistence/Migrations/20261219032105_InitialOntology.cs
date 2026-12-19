using System;
using System.Collections.Generic;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FilmOS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialOntology : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    action = table.Column<string>(type: "character varying(96)", maxLength: 96, nullable: false),
                    object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    object_type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    changes = table.Column<JsonDocument>(type: "jsonb", nullable: true),
                    correlation_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_log", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "idempotency_records",
                columns: table => new
                {
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    operation = table.Column<string>(type: "character varying(96)", maxLength: 96, nullable: false),
                    response = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_idempotency_records", x => new { x.project_id, x.actor_id, x.key });
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(96)", maxLength: 96, nullable: false),
                    schema_version = table.Column<string>(type: "text", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    object_version = table.Column<long>(type: "bigint", nullable: true),
                    payload = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    correlation_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    last_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox_messages", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_users", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "projects",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    format = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    time_zone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    frame_rate_numerator = table.Column<int>(type: "integer", nullable: false),
                    frame_rate_denominator = table.Column<int>(type: "integer", nullable: false),
                    logline = table.Column<string>(type: "text", nullable: true),
                    mode = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    ai_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    archived = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_projects", x => x.id);
                    table.CheckConstraint("ck_projects_frame_rate", "frame_rate_numerator > 0 AND frame_rate_denominator > 0");
                    table.ForeignKey(
                        name: "fk_projects_users_owner_id",
                        column: x => x.owner_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "canvas_layouts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    nodes = table.Column<string>(type: "jsonb", nullable: false),
                    frames = table.Column<string>(type: "jsonb", nullable: false),
                    viewport = table.Column<string>(type: "jsonb", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_canvas_layouts", x => x.id);
                    table.ForeignKey(
                        name: "fk_canvas_layouts_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "connections",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    connector_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    connector_version = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    capabilities = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    credential_reference = table.Column<string>(type: "text", nullable: true),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_connections", x => x.id);
                    table.ForeignKey(
                        name: "fk_connections_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ontology_objects",
                columns: table => new
                {
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    object_type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    retired = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ontology_objects", x => new { x.project_id, x.id });
                    table.ForeignKey(
                        name: "fk_ontology_objects_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "project_members",
                columns: table => new
                {
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    role = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_project_members", x => new { x.project_id, x.user_id });
                    table.ForeignKey(
                        name: "fk_project_members_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_project_members_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "source_artifacts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    media_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    file_name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    content = table.Column<byte[]>(type: "bytea", nullable: false),
                    uploaded_by = table.Column<Guid>(type: "uuid", nullable: true),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    retention_policy = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_source_artifacts", x => x.id);
                    table.CheckConstraint("ck_source_artifacts_size", "size_bytes >= 0");
                    table.ForeignKey(
                        name: "fk_source_artifacts_projects_project_id",
                        column: x => x.project_id,
                        principalTable: "projects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "characters",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    aliases = table.Column<List<string>>(type: "text[]", nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    motivation = table.Column<string>(type: "text", nullable: true),
                    arc = table.Column<string>(type: "text", nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_characters", x => x.id);
                    table.ForeignKey(
                        name: "fk_characters_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "external_object_bindings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    external_project_key = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    object_type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    external_id = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    canonical_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_revision = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    last_seen_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_external_object_bindings", x => x.id);
                    table.ForeignKey(
                        name: "fk_external_object_bindings_connections_connection_id",
                        column: x => x.connection_id,
                        principalTable: "connections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_external_object_bindings_ontology_objects_project_id_canoni",
                        columns: x => new { x.project_id, x.canonical_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ideas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    body = table.Column<string>(type: "text", nullable: true),
                    kind_suggestion = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    visibility = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    certainty = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    color = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    tags = table.Column<List<string>>(type: "text[]", nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_quote = table.Column<string>(type: "text", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ideas", x => x.id);
                    table.ForeignKey(
                        name: "fk_ideas_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "narrative_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    narrative_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    order_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false, collation: "C"),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: true),
                    event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    idea_id = table.Column<Guid>(type: "uuid", nullable: true),
                    label = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    sequence_id = table.Column<Guid>(type: "uuid", nullable: true),
                    note = table.Column<string>(type: "text", nullable: true),
                    estimated_duration_seconds = table.Column<int>(type: "integer", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_narrative_items", x => x.id);
                    table.CheckConstraint("ck_narrative_items_duration", "estimated_duration_seconds IS NULL OR estimated_duration_seconds >= 0");
                    table.CheckConstraint("ck_narrative_items_subject", "scene_id IS NOT NULL OR event_id IS NOT NULL OR idea_id IS NOT NULL OR label IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_narrative_items_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_narrativeitem_eventid_scoped",
                        columns: x => new { x.project_id, x.event_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_narrativeitem_ideaid_scoped",
                        columns: x => new { x.project_id, x.idea_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_narrativeitem_narrativeversionid_scoped",
                        columns: x => new { x.project_id, x.narrative_version_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_narrativeitem_sceneid_scoped",
                        columns: x => new { x.project_id, x.scene_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_narrativeitem_sequenceid_scoped",
                        columns: x => new { x.project_id, x.sequence_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "narrative_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    state = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    author_id = table.Column<Guid>(type: "uuid", nullable: false),
                    visibility = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_narrative_versions", x => x.id);
                    table.ForeignKey(
                        name: "fk_narrative_versions_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_narrativeversion_parentid_scoped",
                        columns: x => new { x.project_id, x.parent_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "relations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    source_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    strength = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    origin = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    confidence = table.Column<double>(type: "double precision", nullable: true),
                    note = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    narrative_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_relations", x => x.id);
                    table.CheckConstraint("ck_relations_confidence", "confidence IS NULL OR (confidence >= 0 AND confidence <= 1)");
                    table.CheckConstraint("ck_relations_no_self", "source_id <> target_id");
                    table.ForeignKey(
                        name: "fk_relations_ontology_objects_project_id_source_id",
                        columns: x => new { x.project_id, x.source_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_relations_ontology_objects_project_id_target_id",
                        columns: x => new { x.project_id, x.target_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "scenes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    summary = table.Column<string>(type: "text", nullable: true),
                    heading = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    setting = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    location_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    time_of_day = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    scene_number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    latest_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    content_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    estimated_duration_seconds = table.Column<int>(type: "integer", nullable: true),
                    color = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scenes", x => x.id);
                    table.CheckConstraint("ck_scenes_duration", "estimated_duration_seconds IS NULL OR estimated_duration_seconds >= 0");
                    table.ForeignKey(
                        name: "fk_scenes_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "screenplay_revisions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    origin = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    source_artifact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    import_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    checksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    title_page = table.Column<string>(type: "jsonb", nullable: false),
                    scene_count = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_screenplay_revisions", x => x.id);
                    table.ForeignKey(
                        name: "fk_screenplay_revisions_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_screenplayrevision_parentid_scoped",
                        columns: x => new { x.project_id, x.parent_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sequences",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    parent_id = table.Column<Guid>(type: "uuid", nullable: true),
                    color = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sequences", x => x.id);
                    table.ForeignKey(
                        name: "fk_sequence_parentid_scoped",
                        columns: x => new { x.project_id, x.parent_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sequences_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "story_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    description = table.Column<string>(type: "text", nullable: true),
                    earliest_label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    latest_label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    earliest = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    latest = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    precision = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    relative_anchor_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    certainty = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    chronology_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true, collation: "C"),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    color = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_story_events", x => x.id);
                    table.CheckConstraint("ck_story_events_interval", "earliest IS NULL OR latest IS NULL OR earliest <= latest");
                    table.ForeignKey(
                        name: "fk_story_events_ontology_objects_project_id_id",
                        columns: x => new { x.project_id, x.id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "import_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_artifact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direction = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    trigger = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    parser_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    mapping_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    counts = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    diagnostics = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    duplicate_of_run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    screenplay_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    narrative_version_id = table.Column<Guid>(type: "uuid", nullable: true),
                    error = table.Column<string>(type: "text", nullable: true),
                    correlation_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    started_by = table.Column<Guid>(type: "uuid", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_import_runs", x => x.id);
                    table.ForeignKey(
                        name: "fk_import_runs_connections_connection_id",
                        column: x => x.connection_id,
                        principalTable: "connections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_import_runs_source_artifacts_source_artifact_id",
                        column: x => x.source_artifact_id,
                        principalTable: "source_artifacts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "scene_revisions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    scene_id = table.Column<Guid>(type: "uuid", nullable: false),
                    screenplay_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    heading = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    blocks = table.Column<string>(type: "jsonb", nullable: false),
                    fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    characters = table.Column<List<string>>(type: "text[]", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scene_revisions", x => x.id);
                    table.ForeignKey(
                        name: "fk_scene_revisions_scenes_scene_id",
                        column: x => x.scene_id,
                        principalTable: "scenes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_scene_revisions_screenplay_revisions_screenplay_revision_id",
                        column: x => x.screenplay_revision_id,
                        principalTable: "screenplay_revisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "object_provenance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    import_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_artifact_id = table.Column<Guid>(type: "uuid", nullable: true),
                    artifact_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    source_revision = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    parser_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    mapping_version = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    match_method = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    field_paths = table.Column<List<string>>(type: "text[]", nullable: false),
                    evidence = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    recorded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_object_provenance", x => x.id);
                    table.ForeignKey(
                        name: "fk_object_provenance_import_runs_import_run_id",
                        column: x => x.import_run_id,
                        principalTable: "import_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_object_provenance_ontology_objects_project_id_object_id",
                        columns: x => new { x.project_id, x.object_id },
                        principalTable: "ontology_objects",
                        principalColumns: new[] { "project_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reconciliation_cases",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    project_id = table.Column<Guid>(type: "uuid", nullable: false),
                    import_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    screenplay_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    object_type = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    source_ordinal = table.Column<int>(type: "integer", nullable: false),
                    source_label = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    candidates = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    incoming = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    provisional_scene_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    resolution = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: true),
                    resolved_scene_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resolved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reconciliation_cases", x => x.id);
                    table.ForeignKey(
                        name: "fk_reconciliation_cases_import_runs_import_run_id",
                        column: x => x.import_run_id,
                        principalTable: "import_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_object_id",
                table: "audit_log",
                column: "object_id");

            migrationBuilder.CreateIndex(
                name: "ix_audit_log_project_id_at",
                table: "audit_log",
                columns: new[] { "project_id", "at" });

            migrationBuilder.CreateIndex(
                name: "ix_canvas_layouts_project_id_owner_id_name",
                table: "canvas_layouts",
                columns: new[] { "project_id", "owner_id", "name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_characters_project_id",
                table: "characters",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_characters_project_id_id",
                table: "characters",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_characters_project_id_name",
                table: "characters",
                columns: new[] { "project_id", "name" });

            migrationBuilder.CreateIndex(
                name: "ix_connections_project_id_connector_type_name",
                table: "connections",
                columns: new[] { "project_id", "connector_type", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_external_object_bindings_canonical_id",
                table: "external_object_bindings",
                column: "canonical_id");

            migrationBuilder.CreateIndex(
                name: "ix_external_object_bindings_connection_id_external_project_key",
                table: "external_object_bindings",
                columns: new[] { "connection_id", "external_project_key", "object_type", "external_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_external_object_bindings_project_id_canonical_id",
                table: "external_object_bindings",
                columns: new[] { "project_id", "canonical_id" });

            migrationBuilder.CreateIndex(
                name: "ix_ideas_project_id",
                table: "ideas",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_ideas_project_id_id",
                table: "ideas",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ideas_project_id_status",
                table: "ideas",
                columns: new[] { "project_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_import_runs_connection_id",
                table: "import_runs",
                column: "connection_id");

            migrationBuilder.CreateIndex(
                name: "ix_import_runs_project_id_started_at",
                table: "import_runs",
                columns: new[] { "project_id", "started_at" });

            migrationBuilder.CreateIndex(
                name: "ix_import_runs_source_artifact_id",
                table: "import_runs",
                column: "source_artifact_id");

            migrationBuilder.CreateIndex(
                name: "ix_narrative_items_narrative_version_id_order_key",
                table: "narrative_items",
                columns: new[] { "narrative_version_id", "order_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_narrative_items_project_id",
                table: "narrative_items",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_narrative_items_project_id_event_id",
                table: "narrative_items",
                columns: new[] { "project_id", "event_id" });

            migrationBuilder.CreateIndex(
                name: "ix_narrative_items_project_id_id",
                table: "narrative_items",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_narrative_items_project_id_idea_id",
                table: "narrative_items",
                columns: new[] { "project_id", "idea_id" });

            migrationBuilder.CreateIndex(
                name: "ix_narrative_items_project_id_narrative_version_id",
                table: "narrative_items",
                columns: new[] { "project_id", "narrative_version_id" });

            migrationBuilder.CreateIndex(
                name: "ix_narrative_items_project_id_scene_id",
                table: "narrative_items",
                columns: new[] { "project_id", "scene_id" });

            migrationBuilder.CreateIndex(
                name: "ix_narrative_items_project_id_sequence_id",
                table: "narrative_items",
                columns: new[] { "project_id", "sequence_id" });

            migrationBuilder.CreateIndex(
                name: "ix_narrative_versions_project_id",
                table: "narrative_versions",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_narrative_versions_project_id_id",
                table: "narrative_versions",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_narrative_versions_project_id_parent_id",
                table: "narrative_versions",
                columns: new[] { "project_id", "parent_id" });

            migrationBuilder.CreateIndex(
                name: "ix_object_provenance_import_run_id",
                table: "object_provenance",
                column: "import_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_object_provenance_project_id_object_id_recorded_at",
                table: "object_provenance",
                columns: new[] { "project_id", "object_id", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "ix_ontology_objects_id",
                table: "ontology_objects",
                column: "id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_ontology_objects_project_id_object_type",
                table: "ontology_objects",
                columns: new[] { "project_id", "object_type" });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_project_id_occurred_at",
                table: "outbox_messages",
                columns: new[] { "project_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_pending",
                table: "outbox_messages",
                column: "occurred_at",
                filter: "processed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_project_members_user_id",
                table: "project_members",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_projects_owner_id",
                table: "projects",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_cases_import_run_id",
                table: "reconciliation_cases",
                column: "import_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_reconciliation_cases_project_id_status",
                table: "reconciliation_cases",
                columns: new[] { "project_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_relations_project_id_source_id",
                table: "relations",
                columns: new[] { "project_id", "source_id" });

            migrationBuilder.CreateIndex(
                name: "ix_relations_project_id_target_id",
                table: "relations",
                columns: new[] { "project_id", "target_id" });

            migrationBuilder.CreateIndex(
                name: "ix_relations_project_id_type",
                table: "relations",
                columns: new[] { "project_id", "type" });

            migrationBuilder.CreateIndex(
                name: "ix_relations_project_id_type_source_id_target_id_narrative_ver",
                table: "relations",
                columns: new[] { "project_id", "type", "source_id", "target_id", "narrative_version_id" },
                unique: true,
                filter: "status IN ('Asserted','Proposed')")
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "ix_scene_revisions_project_id_fingerprint",
                table: "scene_revisions",
                columns: new[] { "project_id", "fingerprint" });

            migrationBuilder.CreateIndex(
                name: "ix_scene_revisions_scene_id_created_at",
                table: "scene_revisions",
                columns: new[] { "scene_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_scene_revisions_screenplay_revision_id_ordinal",
                table: "scene_revisions",
                columns: new[] { "screenplay_revision_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenes_project_id",
                table: "scenes",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_scenes_project_id_content_fingerprint",
                table: "scenes",
                columns: new[] { "project_id", "content_fingerprint" });

            migrationBuilder.CreateIndex(
                name: "ix_scenes_project_id_id",
                table: "scenes",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_scenes_project_id_status",
                table: "scenes",
                columns: new[] { "project_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_screenplay_revisions_project_id",
                table: "screenplay_revisions",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_screenplay_revisions_project_id_id",
                table: "screenplay_revisions",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_screenplay_revisions_project_id_parent_id",
                table: "screenplay_revisions",
                columns: new[] { "project_id", "parent_id" });

            migrationBuilder.CreateIndex(
                name: "ix_sequences_project_id",
                table: "sequences",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_sequences_project_id_id",
                table: "sequences",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sequences_project_id_parent_id",
                table: "sequences",
                columns: new[] { "project_id", "parent_id" });

            migrationBuilder.CreateIndex(
                name: "ix_source_artifacts_project_id_sha256",
                table: "source_artifacts",
                columns: new[] { "project_id", "sha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_story_events_project_id",
                table: "story_events",
                column: "project_id");

            migrationBuilder.CreateIndex(
                name: "ix_story_events_project_id_chronology_key",
                table: "story_events",
                columns: new[] { "project_id", "chronology_key" });

            migrationBuilder.CreateIndex(
                name: "ix_story_events_project_id_id",
                table: "story_events",
                columns: new[] { "project_id", "id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_users_email",
                table: "users",
                column: "email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "canvas_layouts");

            migrationBuilder.DropTable(
                name: "characters");

            migrationBuilder.DropTable(
                name: "external_object_bindings");

            migrationBuilder.DropTable(
                name: "ideas");

            migrationBuilder.DropTable(
                name: "idempotency_records");

            migrationBuilder.DropTable(
                name: "narrative_items");

            migrationBuilder.DropTable(
                name: "narrative_versions");

            migrationBuilder.DropTable(
                name: "object_provenance");

            migrationBuilder.DropTable(
                name: "outbox_messages");

            migrationBuilder.DropTable(
                name: "project_members");

            migrationBuilder.DropTable(
                name: "reconciliation_cases");

            migrationBuilder.DropTable(
                name: "relations");

            migrationBuilder.DropTable(
                name: "scene_revisions");

            migrationBuilder.DropTable(
                name: "sequences");

            migrationBuilder.DropTable(
                name: "story_events");

            migrationBuilder.DropTable(
                name: "import_runs");

            migrationBuilder.DropTable(
                name: "scenes");

            migrationBuilder.DropTable(
                name: "screenplay_revisions");

            migrationBuilder.DropTable(
                name: "connections");

            migrationBuilder.DropTable(
                name: "source_artifacts");

            migrationBuilder.DropTable(
                name: "ontology_objects");

            migrationBuilder.DropTable(
                name: "projects");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
