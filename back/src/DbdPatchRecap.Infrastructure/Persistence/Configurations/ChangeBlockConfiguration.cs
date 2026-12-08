using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence.Conversions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using NpgsqlTypes;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class ChangeBlockConfiguration : IEntityTypeConfiguration<ChangeBlock>
{
    /// <summary>Propriété fantôme de la colonne <c>search_vector</c>, à lire par <c>EF.Property&lt;NpgsqlTsVector&gt;</c>.</summary>
    public const string SearchVector = "SearchVector";

    public void Configure(EntityTypeBuilder<ChangeBlock> builder)
    {
        builder.HasKey(block => block.Id);
        builder.HasIndex(block => new { block.PatchId, block.SourceNoteId, block.Ordinal }).IsUnique();
        builder.HasIndex(block => new { block.PatchId, block.Role });
        builder.HasIndex(block => block.SourceNoteId);
        builder.HasIndex(block => block.SectionId);

        builder.PrimitiveCollection(block => block.Natures)
            .ElementType(element => element.HasConversion<EnumTextConverter<Nature>>());
        builder.PrimitiveCollection(block => block.NatureRules);

        builder.Property<NpgsqlTsVector>(SearchVector)
            .HasComputedColumnSql("to_tsvector('english'::regconfig, search_text)", stored: true);
        builder.HasIndex(SearchVector).HasMethod("gin");

        builder.HasOne(block => block.Patch)
            .WithMany(patch => patch.Blocks)
            .HasForeignKey(block => block.PatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(block => block.SourceNote)
            .WithMany()
            .HasForeignKey(block => block.SourceNoteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(block => block.Section)
            .WithMany()
            .HasForeignKey(block => block.SectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
