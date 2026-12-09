using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class SourceNoteConfiguration : IEntityTypeConfiguration<SourceNote>
{
    public void Configure(EntityTypeBuilder<SourceNote> builder)
    {
        builder.HasKey(note => note.Id);
        builder.Property(note => note.ExternalId).HasMaxLength(64);
        builder.Property(note => note.ContentSha256).HasMaxLength(64).IsFixedLength();
        builder.Property(note => note.RevisionSha256).HasMaxLength(64).IsFixedLength();
        builder.HasIndex(note => new { note.Source, note.ExternalId, note.RevisionSha256 }).IsUnique();
        builder.HasIndex(note => note.PublishedAt);

        builder.HasOne(note => note.SupersededBy)
            .WithMany()
            .HasForeignKey(note => note.SupersededById)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
