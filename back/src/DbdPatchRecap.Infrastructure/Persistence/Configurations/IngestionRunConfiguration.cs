using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Configurations;

internal sealed class IngestionRunConfiguration : IEntityTypeConfiguration<IngestionRun>
{
    public void Configure(EntityTypeBuilder<IngestionRun> builder)
    {
        builder.HasKey(run => run.Id);
        // Version des données : max(id) des exécutions qui ont modifié la base.
        builder.HasIndex(run => run.Id).HasFilter("changed_data").HasDatabaseName("ix_ingestion_runs_changed_data");
        builder.HasIndex(run => run.StartedAt);
    }
}
