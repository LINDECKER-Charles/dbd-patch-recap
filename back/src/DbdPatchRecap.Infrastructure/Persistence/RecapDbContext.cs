using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence.Conversions;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Infrastructure.Persistence;

public sealed class RecapDbContext(DbContextOptions<RecapDbContext> options) : DbContext(options)
{
    public DbSet<SourceNote> SourceNotes => Set<SourceNote>();

    public DbSet<SourceNoteAlias> SourceNoteAliases => Set<SourceNoteAlias>();

    public DbSet<Patch> Patches => Set<Patch>();

    public DbSet<PatchNote> PatchNotes => Set<PatchNote>();

    public DbSet<Section> Sections => Set<Section>();

    public DbSet<ChangeBlock> ChangeBlocks => Set<ChangeBlock>();

    public DbSet<ChangeLine> ChangeLines => Set<ChangeLine>();

    public DbSet<BlockElement> BlockElements => Set<BlockElement>();

    public DbSet<Element> Elements => Set<Element>();

    public DbSet<ElementAlias> ElementAliases => Set<ElementAlias>();

    public DbSet<ElementState> ElementStates => Set<ElementState>();

    public DbSet<IngestionRun> IngestionRuns => Set<IngestionRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pg_trgm");
        modelBuilder.HasPostgresExtension("unaccent");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RecapDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        StoreAsText<Role>(configurationBuilder);
        StoreAsText<Channel>(configurationBuilder);
        StoreAsText<PatchType>(configurationBuilder);
        StoreAsText<Nature>(configurationBuilder);
        StoreAsText<ElementKind>(configurationBuilder);
        StoreAsText<Category>(configurationBuilder);
        StoreAsText<BlockRole>(configurationBuilder);
        StoreAsText<LineStatus>(configurationBuilder);
        StoreAsText<NoteKind>(configurationBuilder);
        StoreAsText<SourceKind>(configurationBuilder);
        StoreAsText<ElementOrigin>(configurationBuilder);
        StoreAsText<ElementLinkKind>(configurationBuilder);
        StoreAsText<AliasSource>(configurationBuilder);
        StoreAsText<IngestionRunKind>(configurationBuilder);
        StoreAsText<IngestionRunStatus>(configurationBuilder);
    }

    // Couvre aussi les colonnes nullables et les paramètres de requête (comparaison à une constante).
    private static void StoreAsText<TEnum>(ModelConfigurationBuilder configurationBuilder)
        where TEnum : struct, Enum
    {
        configurationBuilder.Properties<TEnum>().HaveConversion<EnumTextConverter<TEnum>>();
        configurationBuilder.DefaultTypeMapping<TEnum>().HasConversion<EnumTextConverter<TEnum>>();
    }
}
