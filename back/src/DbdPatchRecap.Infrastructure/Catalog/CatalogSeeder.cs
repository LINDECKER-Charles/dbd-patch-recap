using System.Globalization;
using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Infrastructure.Catalog;

/// <summary>
/// Charge le référentiel embarqué : upsert idempotent par clé, en une transaction. Un élément découvert par l'ingestion
/// dont la clé entre au référentiel est promu (nom, propriétaire, alias du référentiel) ; ses alias relevés restent.
/// Les formes normalisées de tous les éléments et alias sont recalculées (règle de <see cref="NameNormalizer"/>
/// modifiée sans migration). Rien n'est jamais supprimé, hors alias devenus identiques après ce recalcul et nom
/// français remplacé (<see cref="AliasSource.French"/>).
/// </summary>
public sealed class CatalogSeeder(RecapDbContext database)
{
    public async Task<CatalogSeedReport> SeedAsync(CancellationToken cancellationToken)
    {
        var document = await CatalogSeedSource.LoadAsync(cancellationToken).ConfigureAwait(false);
        var seeds = Validate(document.Elements);
        try
        {
            return await SeedCoreAsync(seeds, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            database.ChangeTracker.Clear();
        }
    }

    private async Task<CatalogSeedReport> SeedCoreAsync(List<CatalogSeedElement> seeds, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        var existing = await database.Elements
            .Include(element => element.Aliases)
            .ToDictionaryAsync(element => element.Key, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);
        Renormalize(existing.Values);

        var applied = new List<(CatalogSeedElement Seed, Element Element)>(seeds.Count);
        int inserted = 0, promoted = 0, aliasesAdded = 0;
        foreach (var seed in seeds)
        {
            if (existing.TryGetValue(seed.Key, out var element))
            {
                if (element.Origin == ElementOrigin.Discovered)
                {
                    // The Good Guy, découvert avant d'entrer au référentiel : même clé, il en prend les données.
                    element.Origin = ElementOrigin.Catalog;
                    promoted++;
                }
                else
                {
                    aliasesAdded += KeepFormerName(element, seed.Name);
                }
            }
            else
            {
                element = new Element { Key = seed.Key, Slug = ElementKey.SlugOf(seed.Key), Name = seed.Name, NormalizedName = string.Empty, Origin = ElementOrigin.Catalog };
                existing.Add(seed.Key, element);
                database.Elements.Add(element);
                inserted++;
            }

            Apply(seed, element);
            aliasesAdded += AddAliases(element, seed.Aliases ?? []);
            aliasesAdded += SyncFrenchName(element);
            applied.Add((seed, element));
        }

        // Les propriétaires sont résolus une fois toutes les clés présentes, quel que soit l'ordre du fichier.
        foreach (var (seed, element) in applied)
        {
            element.Owner = seed.OwnerKey is null ? null : existing[seed.OwnerKey];
        }

        database.ChangeTracker.DetectChanges();
        var updated = database.ChangeTracker.Entries<Element>()
            .Where(entry => entry.State == EntityState.Modified)
            .Select(entry => entry.Entity.Id)
            .Concat(database.ChangeTracker.Entries<ElementAlias>()
                .Where(entry => entry.State is EntityState.Modified or EntityState.Deleted)
                .Select(entry => entry.Entity.ElementId))
            .Distinct()
            .Count();
        await database.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return new CatalogSeedReport(seeds.Count, inserted, updated, promoted, aliasesAdded);
    }

    /// <summary>
    /// Forme normalisée recalculée pour chaque élément et alias déjà en base, découverts compris. Deux alias d'un élément
    /// devenus identiques (« Monitor &amp; Abuse », « Monitor and Abuse ») n'en font plus qu'un : celui du référentiel.
    /// </summary>
    private void Renormalize(IEnumerable<Element> elements)
    {
        foreach (var element in elements)
        {
            element.NormalizedName = NameNormalizer.Normalize(element.Name);
            var kept = new HashSet<string>(StringComparer.Ordinal);
            foreach (var alias in element.Aliases.OrderBy(alias => alias.Source).ThenBy(alias => alias.Id).ToList())
            {
                alias.Normalized = NameNormalizer.Normalize(alias.Alias);
                if (!kept.Add(alias.Normalized))
                {
                    element.Aliases.Remove(alias);
                    database.ElementAliases.Remove(alias);
                }
            }
        }
    }

    private static void Apply(CatalogSeedElement seed, Element element)
    {
        element.Kind = EnumText.Parse<ElementKind>(seed.Kind);
        element.Name = seed.Name;
        element.NormalizedName = NameNormalizer.Normalize(seed.Name);
        element.NameFr = seed.NameFr;
        element.Role = seed.Role is null ? null : EnumText.Parse<Role>(seed.Role);
        element.ChapterKey = seed.ChapterKey;
        element.ChapterNumber = seed.Number;
        element.ReleaseDate = seed.ReleaseDate is null ? null : DateOnly.ParseExact(seed.ReleaseDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        element.SummaryEn = seed.Description;
        element.SummaryFr = seed.DescriptionFr;
        element.Inclusion = seed.Inclusion;
        element.Media = ToMedia(seed.Media);
    }

    // Un élément renommé dans le référentiel garde son ancien nom comme alias, pour la recherche (F7).
    private static int KeepFormerName(Element element, string newName) =>
        string.Equals(element.Name, newName, StringComparison.Ordinal) ? 0 : AddAliases(element, [element.Name]);

    private static int AddAliases(Element element, IEnumerable<string> aliases)
    {
        var added = 0;
        foreach (var alias in aliases)
        {
            var normalized = NameNormalizer.Normalize(alias);
            var existing = normalized.Length == 0 ? null : element.Aliases.Find(known => known.Normalized == normalized);
            if (existing is { Source: AliasSource.French })
            {
                // L'analyse ne lit que les alias du référentiel : un nom français homonyme lui cède sa ligne.
                existing.Alias = alias;
                existing.Source = AliasSource.Catalog;
                added++;
                continue;
            }

            if (normalized.Length == 0 || existing is not null)
            {
                continue;
            }

            element.Aliases.Add(new ElementAlias { Alias = alias, Normalized = normalized, Source = AliasSource.Catalog });
            added++;
        }

        return added;
    }

    /// <summary>
    /// Le nom français cherchable suit <see cref="Element.NameFr"/> : un seul alias <see cref="AliasSource.French"/>, retiré
    /// quand le nom français disparaît ou se confond avec le nom anglais ou un autre alias (déjà cherchable).
    /// </summary>
    private int SyncFrenchName(Element element)
    {
        var normalized = element.NameFr is null ? string.Empty : NameNormalizer.Normalize(element.NameFr);
        var wanted = normalized.Length > 0
            && normalized != element.NormalizedName
            && !element.Aliases.Exists(alias => alias.Source != AliasSource.French && alias.Normalized == normalized);
        var current = element.Aliases.Where(alias => alias.Source == AliasSource.French).ToList();
        if (wanted && current is [var kept] && kept.Normalized == normalized)
        {
            kept.Alias = element.NameFr!;
            return 0;
        }

        foreach (var stale in current)
        {
            element.Aliases.Remove(stale);
            database.ElementAliases.Remove(stale);
        }

        if (!wanted)
        {
            return 0;
        }

        element.Aliases.Add(new ElementAlias { Alias = element.NameFr!, Normalized = normalized, Source = AliasSource.French });
        return 1;
    }

    private static ElementMedia ToMedia(CatalogSeedMedia? media) =>
        media is null
            ? ElementMedia.None
            : new ElementMedia
            {
                Icon = media.Icon,
                Portrait = media.Portrait,
                Render = media.Render,
                RenderAlt = media.RenderAlt,
                Background = media.Background,
                BackgroundAlt = media.BackgroundAlt,
                Keyart = media.Keyart,
                Logo = media.Logo,
                Views = media.Views ?? [],
            };

    private static List<CatalogSeedElement> Validate(IReadOnlyList<CatalogSeedElement> seeds)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var errors = new List<string>();
        foreach (var seed in seeds)
        {
            if (!keys.Add(seed.Key))
            {
                errors.Add($"clé en double {seed.Key}");
            }

            if (!ElementKey.TryParse(seed.Key, out var kind, out _) || !EnumText.TryParse<ElementKind>(seed.Kind, out var declared) || kind != declared)
            {
                errors.Add($"clé {seed.Key} incohérente avec le type '{seed.Kind}'");
            }

            if (seed.Role is not null && !EnumText.TryParse<Role>(seed.Role, out _))
            {
                errors.Add($"{seed.Key} : rôle inconnu '{seed.Role}'");
            }
        }

        errors.AddRange(seeds
            .Where(seed => seed.OwnerKey is not null && !keys.Contains(seed.OwnerKey))
            .Select(seed => $"{seed.Key} : propriétaire {seed.OwnerKey} absent du référentiel"));

        return errors.Count == 0
            ? [.. seeds]
            : throw new InvalidDataException($"Référentiel invalide : {string.Join(" ; ", errors)}.");
    }
}
