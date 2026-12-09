using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class ElementAliasConfiguration : IEntityTypeConfiguration<ElementAlias>
{
    public void Configure(EntityTypeBuilder<ElementAlias> builder)
    {
        builder.HasKey(alias => alias.Id);
        builder.HasIndex(alias => new { alias.ElementId, alias.Normalized }).IsUnique();
        builder.HasIndex(alias => alias.Normalized).HasMethod("gin").HasOperators("gin_trgm_ops");

        builder.HasOne(alias => alias.Element)
            .WithMany(element => element.Aliases)
            .HasForeignKey(alias => alias.ElementId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(alias => alias.UntilPatch)
            .WithMany()
            .HasForeignKey(alias => alias.UntilPatchId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
