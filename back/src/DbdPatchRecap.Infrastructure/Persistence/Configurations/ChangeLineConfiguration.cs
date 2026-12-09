using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class ChangeLineConfiguration : IEntityTypeConfiguration<ChangeLine>
{
    public void Configure(EntityTypeBuilder<ChangeLine> builder)
    {
        builder.HasKey(line => line.Id);
        builder.HasIndex(line => new { line.BlockId, line.Ordinal }).IsUnique();

        builder.HasOne(line => line.Block)
            .WithMany(block => block.Lines)
            .HasForeignKey(line => line.BlockId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
