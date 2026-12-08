using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class PatchConfiguration : IEntityTypeConfiguration<Patch>
{
    public void Configure(EntityTypeBuilder<Patch> builder)
    {
        builder.HasKey(patch => patch.Id);
        builder.Property(patch => patch.Slug).HasMaxLength(32);
        builder.Property(patch => patch.Version).HasMaxLength(16);
        builder.Property(patch => patch.ChapterNumber).HasMaxLength(16);
        builder.HasIndex(patch => patch.Slug).IsUnique();
        builder.HasIndex(patch => new { patch.Version, patch.Channel }).IsUnique();
        builder.HasIndex(patch => new { patch.Channel, patch.ReleasedOn });
    }
}
