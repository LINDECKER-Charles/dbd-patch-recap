using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DbdPatchRecap.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Une révision d'annonce est identifiée par son titre et son contenu (<c>revision_sha256</c>), plus par son seul
    /// contenu : un titre corrigé sur Steam change la classe, la version ou le type du patch.
    /// </summary>
    public partial class RevisionFingerprint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_source_notes_source_external_id_content_sha256",
                table: "source_notes");

            migrationBuilder.AddColumn<string>(
                name: "revision_sha256",
                table: "source_notes",
                type: "character(64)",
                fixedLength: true,
                maxLength: 64,
                nullable: true);

            // Même calcul que EfIngestionStore.RevisionHash : SHA-256 de UTF-8(titre + "\n" + contenu), titre non retouché.
            migrationBuilder.Sql(
                """
                UPDATE source_notes
                SET revision_sha256 = encode(sha256(convert_to(title || E'\n' || content, 'UTF8')), 'hex');
                ALTER TABLE source_notes ALTER COLUMN revision_sha256 SET NOT NULL;
                """);

            migrationBuilder.CreateIndex(
                name: "ix_source_notes_source_external_id_revision_sha256",
                table: "source_notes",
                columns: new[] { "source", "external_id", "revision_sha256" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Échoue si une annonce a deux révisions de même contenu (titre seul modifié) : elles ne tiennent pas dans l'ancien schéma.
            migrationBuilder.DropIndex(
                name: "ix_source_notes_source_external_id_revision_sha256",
                table: "source_notes");

            migrationBuilder.DropColumn(
                name: "revision_sha256",
                table: "source_notes");

            migrationBuilder.CreateIndex(
                name: "ix_source_notes_source_external_id_content_sha256",
                table: "source_notes",
                columns: new[] { "source", "external_id", "content_sha256" },
                unique: true);
        }
    }
}
