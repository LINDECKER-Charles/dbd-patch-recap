using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class BlockElementConfiguration : IEntityTypeConfiguration<BlockElement>
{
    public void Configure(EntityTypeBuilder<BlockElement> builder)
    {
        builder.HasKey(link => new { link.BlockId, link.Link, link.Position });
        builder.HasIndex(link => link.ElementId);

        builder.HasOne(link => link.Block)
            .WithMany(block => block.Elements)
            .HasForeignKey(link => link.BlockId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(link => link.Element)
            .WithMany()
            .HasForeignKey(link => link.ElementId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
