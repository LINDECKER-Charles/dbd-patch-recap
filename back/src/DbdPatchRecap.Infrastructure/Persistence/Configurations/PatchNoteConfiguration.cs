using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class PatchNoteConfiguration : IEntityTypeConfiguration<PatchNote>
{
    public void Configure(EntityTypeBuilder<PatchNote> builder)
    {
        builder.HasKey(link => new { link.PatchId, link.SourceNoteId });
        builder.HasIndex(link => link.SourceNoteId);

        builder.HasOne(link => link.Patch)
            .WithMany(patch => patch.Notes)
            .HasForeignKey(link => link.PatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(link => link.SourceNote)
            .WithMany(note => note.Patches)
            .HasForeignKey(link => link.SourceNoteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
