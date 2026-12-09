using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class SectionConfiguration : IEntityTypeConfiguration<Section>
{
    public void Configure(EntityTypeBuilder<Section> builder)
    {
        builder.HasKey(section => section.Id);
        builder.HasIndex(section => new { section.PatchId, section.SourceNoteId, section.Ordinal }).IsUnique();
        builder.HasIndex(section => section.SourceNoteId);

        builder.HasOne(section => section.Patch)
            .WithMany(patch => patch.Sections)
            .HasForeignKey(section => section.PatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(section => section.SourceNote)
            .WithMany()
            .HasForeignKey(section => section.SourceNoteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(section => section.Parent)
            .WithMany()
            .HasForeignKey(section => section.ParentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
