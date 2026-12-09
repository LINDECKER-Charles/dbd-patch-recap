using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class SourceNoteAliasConfiguration : IEntityTypeConfiguration<SourceNoteAlias>
{
    public void Configure(EntityTypeBuilder<SourceNoteAlias> builder)
    {
        builder.HasKey(alias => alias.Id);
        builder.Property(alias => alias.ExternalId).HasMaxLength(64);
        builder.HasIndex(alias => alias.ExternalId).IsUnique();

        builder.HasOne(alias => alias.SourceNote)
            .WithMany(note => note.Aliases)
            .HasForeignKey(alias => alias.SourceNoteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
