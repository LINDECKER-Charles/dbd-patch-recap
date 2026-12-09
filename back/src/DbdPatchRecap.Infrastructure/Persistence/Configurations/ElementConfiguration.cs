using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Infrastructure.Persistence.Conversions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class ElementConfiguration : IEntityTypeConfiguration<Element>
{
    public void Configure(EntityTypeBuilder<Element> builder)
    {
        builder.HasKey(element => element.Id);
        builder.Property(element => element.Key).HasMaxLength(160);
        builder.Property(element => element.Slug).HasMaxLength(150);
        builder.Property(element => element.ChapterKey).HasMaxLength(160);
        builder.Property(element => element.ChapterNumber).HasMaxLength(16);
        builder.Property(element => element.Inclusion).HasMaxLength(32);
        builder.Property(element => element.Media).IsJsonbMedia();

        builder.HasIndex(element => element.Key).IsUnique();
        builder.HasIndex(element => new { element.Kind, element.Slug }).IsUnique();
        builder.HasIndex(element => element.OwnerId);
        builder.HasIndex(element => element.NormalizedName).HasMethod("gin").HasOperators("gin_trgm_ops");

        builder.HasOne(element => element.Owner)
            .WithMany(owner => owner.Children)
            .HasForeignKey(element => element.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
