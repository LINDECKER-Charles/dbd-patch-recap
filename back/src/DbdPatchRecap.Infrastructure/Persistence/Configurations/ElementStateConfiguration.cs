using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Infrastructure.Persistence.Conversions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class ElementStateConfiguration : IEntityTypeConfiguration<ElementState>
{
    public void Configure(EntityTypeBuilder<ElementState> builder)
    {
        builder.HasKey(state => state.Id);
        builder.Property(state => state.Lines).IsJsonbStringList();
        builder.HasIndex(state => new { state.ElementId, state.BlockId }).IsUnique();
        builder.HasIndex(state => new { state.ElementId, state.PatchId });
        builder.HasIndex(state => state.BlockId);

        builder.HasOne(state => state.Element)
            .WithMany()
            .HasForeignKey(state => state.ElementId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(state => state.Patch)
            .WithMany()
            .HasForeignKey(state => state.PatchId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(state => state.Block)
            .WithMany()
            .HasForeignKey(state => state.BlockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
