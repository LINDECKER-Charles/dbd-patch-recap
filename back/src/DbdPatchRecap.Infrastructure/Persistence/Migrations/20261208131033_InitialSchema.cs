using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using NpgsqlTypes;

#nullable disable

namespace DbdPatchRecap.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

            migrationBuilder.CreateTable(
                name: "elements",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    key = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false),
                    slug = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    normalized_name = table.Column<string>(type: "text", nullable: false),
                    name_fr = table.Column<string>(type: "text", nullable: true),
                    role = table.Column<string>(type: "text", nullable: true),
                    owner_id = table.Column<long>(type: "bigint", nullable: true),
                    chapter_key = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    chapter_number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    release_date = table.Column<DateOnly>(type: "date", nullable: true),
                    summary_en = table.Column<string>(type: "text", nullable: true),
                    summary_fr = table.Column<string>(type: "text", nullable: true),
                    inclusion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    media = table.Column<string>(type: "jsonb", nullable: false),
                    origin = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_elements", x => x.id);
                    table.ForeignKey(
                        name: "fk_elements_elements_owner_id",
                        column: x => x.owner_id,
                        principalTable: "elements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ingestion_runs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    kind = table.Column<string>(type: "text", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    fetched = table.Column<int>(type: "integer", nullable: false),
                    new_notes = table.Column<int>(type: "integer", nullable: false),
                    parsed_notes = table.Column<int>(type: "integer", nullable: false),
                    changed_data = table.Column<bool>(type: "boolean", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ingestion_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "patches",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    slug = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    version = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    version_sort = table.Column<long>(type: "bigint", nullable: false),
                    channel = table.Column<string>(type: "text", nullable: false),
                    type = table.Column<string>(type: "text", nullable: false),
                    name = table.Column<string>(type: "text", nullable: true),
                    chapter_number = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    released_on = table.Column<DateOnly>(type: "date", nullable: false),
                    complete = table.Column<bool>(type: "boolean", nullable: false),
                    parser_version = table.Column<int>(type: "integer", nullable: false),
                    parsed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_patches", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "source_notes",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    source = table.Column<string>(type: "text", nullable: false),
                    external_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    url = table.Column<string>(type: "text", nullable: true),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fetched_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    content = table.Column<string>(type: "text", nullable: false),
                    content_sha256 = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    tags = table.Column<List<string>>(type: "text[]", nullable: false),
                    superseded_by_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_source_notes", x => x.id);
                    table.ForeignKey(
                        name: "fk_source_notes_source_notes_superseded_by_id",
                        column: x => x.superseded_by_id,
                        principalTable: "source_notes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "element_aliases",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    element_id = table.Column<long>(type: "bigint", nullable: false),
                    alias = table.Column<string>(type: "text", nullable: false),
                    normalized = table.Column<string>(type: "text", nullable: false),
                    until_patch_id = table.Column<long>(type: "bigint", nullable: true),
                    source = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_element_aliases", x => x.id);
                    table.ForeignKey(
                        name: "fk_element_aliases_elements_element_id",
                        column: x => x.element_id,
                        principalTable: "elements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_element_aliases_patches_until_patch_id",
                        column: x => x.until_patch_id,
                        principalTable: "patches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "patch_notes",
                columns: table => new
                {
                    patch_id = table.Column<long>(type: "bigint", nullable: false),
                    source_note_id = table.Column<long>(type: "bigint", nullable: false),
                    kind = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_patch_notes", x => new { x.patch_id, x.source_note_id });
                    table.ForeignKey(
                        name: "fk_patch_notes_patches_patch_id",
                        column: x => x.patch_id,
                        principalTable: "patches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_patch_notes_source_notes_source_note_id",
                        column: x => x.source_note_id,
                        principalTable: "source_notes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sections",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    patch_id = table.Column<long>(type: "bigint", nullable: false),
                    source_note_id = table.Column<long>(type: "bigint", nullable: false),
                    parent_id = table.Column<long>(type: "bigint", nullable: true),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    label = table.Column<string>(type: "text", nullable: false),
                    path = table.Column<List<string>>(type: "text[]", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false),
                    category = table.Column<string>(type: "text", nullable: false),
                    topic = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sections", x => x.id);
                    table.ForeignKey(
                        name: "fk_sections_patches_patch_id",
                        column: x => x.patch_id,
                        principalTable: "patches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_sections_sections_parent_id",
                        column: x => x.parent_id,
                        principalTable: "sections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_sections_source_notes_source_note_id",
                        column: x => x.source_note_id,
                        principalTable: "source_notes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "source_note_aliases",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    source_note_id = table.Column<long>(type: "bigint", nullable: false),
                    external_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_source_note_aliases", x => x.id);
                    table.ForeignKey(
                        name: "fk_source_note_aliases_source_notes_source_note_id",
                        column: x => x.source_note_id,
                        principalTable: "source_notes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "change_blocks",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    patch_id = table.Column<long>(type: "bigint", nullable: false),
                    source_note_id = table.Column<long>(type: "bigint", nullable: false),
                    section_id = table.Column<long>(type: "bigint", nullable: true),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    role = table.Column<string>(type: "text", nullable: false),
                    category = table.Column<string>(type: "text", nullable: false),
                    topic = table.Column<string>(type: "text", nullable: true),
                    natures = table.Column<string[]>(type: "text[]", nullable: false),
                    nature_rules = table.Column<List<string>>(type: "text[]", nullable: false),
                    nature_suggestion = table.Column<string>(type: "text", nullable: true),
                    deferred = table.Column<bool>(type: "boolean", nullable: false),
                    full_text = table.Column<bool>(type: "boolean", nullable: false),
                    search_text = table.Column<string>(type: "text", nullable: false),
                    search_vector = table.Column<NpgsqlTsVector>(type: "tsvector", nullable: true, computedColumnSql: "to_tsvector('english'::regconfig, search_text)", stored: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_change_blocks", x => x.id);
                    table.ForeignKey(
                        name: "fk_change_blocks_patches_patch_id",
                        column: x => x.patch_id,
                        principalTable: "patches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_change_blocks_sections_section_id",
                        column: x => x.section_id,
                        principalTable: "sections",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_change_blocks_source_notes_source_note_id",
                        column: x => x.source_note_id,
                        principalTable: "source_notes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "block_elements",
                columns: table => new
                {
                    block_id = table.Column<long>(type: "bigint", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    link = table.Column<string>(type: "text", nullable: false),
                    element_id = table.Column<long>(type: "bigint", nullable: false),
                    rule = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_block_elements", x => new { x.block_id, x.link, x.position });
                    table.ForeignKey(
                        name: "fk_block_elements_change_blocks_block_id",
                        column: x => x.block_id,
                        principalTable: "change_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_block_elements_elements_element_id",
                        column: x => x.element_id,
                        principalTable: "elements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "change_lines",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    block_id = table.Column<long>(type: "bigint", nullable: false),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    depth = table.Column<int>(type: "integer", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    previous_value = table.Column<string>(type: "text", nullable: true),
                    dev_note = table.Column<bool>(type: "boolean", nullable: false),
                    heading = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_change_lines", x => x.id);
                    table.ForeignKey(
                        name: "fk_change_lines_change_blocks_block_id",
                        column: x => x.block_id,
                        principalTable: "change_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "element_states",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    element_id = table.Column<long>(type: "bigint", nullable: false),
                    patch_id = table.Column<long>(type: "bigint", nullable: false),
                    block_id = table.Column<long>(type: "bigint", nullable: false),
                    lines = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_element_states", x => x.id);
                    table.ForeignKey(
                        name: "fk_element_states_change_blocks_block_id",
                        column: x => x.block_id,
                        principalTable: "change_blocks",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_element_states_elements_element_id",
                        column: x => x.element_id,
                        principalTable: "elements",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_element_states_patches_patch_id",
                        column: x => x.patch_id,
                        principalTable: "patches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_block_elements_element_id",
                table: "block_elements",
                column: "element_id");

            migrationBuilder.CreateIndex(
                name: "ix_change_blocks_patch_id_role",
                table: "change_blocks",
                columns: new[] { "patch_id", "role" });

            migrationBuilder.CreateIndex(
                name: "ix_change_blocks_patch_id_source_note_id_ordinal",
                table: "change_blocks",
                columns: new[] { "patch_id", "source_note_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_change_blocks_search_vector",
                table: "change_blocks",
                column: "search_vector")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "ix_change_blocks_section_id",
                table: "change_blocks",
                column: "section_id");

            migrationBuilder.CreateIndex(
                name: "ix_change_blocks_source_note_id",
                table: "change_blocks",
                column: "source_note_id");

            migrationBuilder.CreateIndex(
                name: "ix_change_lines_block_id_ordinal",
                table: "change_lines",
                columns: new[] { "block_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_element_aliases_element_id_normalized",
                table: "element_aliases",
                columns: new[] { "element_id", "normalized" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_element_aliases_normalized",
                table: "element_aliases",
                column: "normalized")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_element_aliases_until_patch_id",
                table: "element_aliases",
                column: "until_patch_id");

            migrationBuilder.CreateIndex(
                name: "ix_element_states_block_id",
                table: "element_states",
                column: "block_id");

            migrationBuilder.CreateIndex(
                name: "ix_element_states_element_id_block_id",
                table: "element_states",
                columns: new[] { "element_id", "block_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_element_states_element_id_patch_id",
                table: "element_states",
                columns: new[] { "element_id", "patch_id" });

            migrationBuilder.CreateIndex(
                name: "ix_element_states_patch_id",
                table: "element_states",
                column: "patch_id");

            migrationBuilder.CreateIndex(
                name: "ix_elements_key",
                table: "elements",
                column: "key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_elements_kind_slug",
                table: "elements",
                columns: new[] { "kind", "slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_elements_normalized_name",
                table: "elements",
                column: "normalized_name")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_elements_owner_id",
                table: "elements",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_ingestion_runs_changed_data",
                table: "ingestion_runs",
                column: "id",
                filter: "changed_data");

            migrationBuilder.CreateIndex(
                name: "ix_ingestion_runs_started_at",
                table: "ingestion_runs",
                column: "started_at");

            migrationBuilder.CreateIndex(
                name: "ix_patch_notes_source_note_id",
                table: "patch_notes",
                column: "source_note_id");

            migrationBuilder.CreateIndex(
                name: "ix_patches_channel_released_on",
                table: "patches",
                columns: new[] { "channel", "released_on" });

            migrationBuilder.CreateIndex(
                name: "ix_patches_slug",
                table: "patches",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_patches_version_channel",
                table: "patches",
                columns: new[] { "version", "channel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sections_parent_id",
                table: "sections",
                column: "parent_id");

            migrationBuilder.CreateIndex(
                name: "ix_sections_patch_id_source_note_id_ordinal",
                table: "sections",
                columns: new[] { "patch_id", "source_note_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sections_source_note_id",
                table: "sections",
                column: "source_note_id");

            migrationBuilder.CreateIndex(
                name: "ix_source_note_aliases_external_id",
                table: "source_note_aliases",
                column: "external_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_source_note_aliases_source_note_id",
                table: "source_note_aliases",
                column: "source_note_id");

            migrationBuilder.CreateIndex(
                name: "ix_source_notes_published_at",
                table: "source_notes",
                column: "published_at");

            migrationBuilder.CreateIndex(
                name: "ix_source_notes_source_external_id_content_sha256",
                table: "source_notes",
                columns: new[] { "source", "external_id", "content_sha256" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_source_notes_superseded_by_id",
                table: "source_notes",
                column: "superseded_by_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "block_elements");

            migrationBuilder.DropTable(
                name: "change_lines");

            migrationBuilder.DropTable(
                name: "element_aliases");

            migrationBuilder.DropTable(
                name: "element_states");

            migrationBuilder.DropTable(
                name: "ingestion_runs");

            migrationBuilder.DropTable(
                name: "patch_notes");

            migrationBuilder.DropTable(
                name: "source_note_aliases");

            migrationBuilder.DropTable(
                name: "change_blocks");

            migrationBuilder.DropTable(
                name: "elements");

            migrationBuilder.DropTable(
                name: "sections");

            migrationBuilder.DropTable(
                name: "patches");

            migrationBuilder.DropTable(
                name: "source_notes");
        }
    }
}
