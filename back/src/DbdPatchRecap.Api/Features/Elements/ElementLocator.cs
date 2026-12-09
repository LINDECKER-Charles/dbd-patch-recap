using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Ingestion.Analysis;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Features.Elements;

/// <summary>Résultat de la résolution d'un couple (type, slug).</summary>
internal sealed record ElementLookup(ElementEntry? Element, string? CurrentSlug)
{
    public static readonly ElementLookup Missing = new(null, null);
}

/// <summary>
/// Trouve un élément par son slug courant, ou par un ancien slug ; type et slug ignorent la casse. Le
/// schéma ne garde pas les anciens slugs : celui d'un ancien nom se recalcule par la règle de slug du
/// référentiel (<see cref="ElementCatalog.Slug"/>), en gardant le préfixe ou le suffixe que porte le slug
/// courant autour de son nom (royaume d'une carte, propriétaire d'un add-on homonyme). Un ancien slug
/// porté par plusieurs éléments n'est pas résolu (404).
/// </summary>
internal sealed class ElementLocator(RecapDbContext database)
{
    public async Task<ElementLookup> FindAsync(string kindText, string slug, ReferenceData reference, CancellationToken cancellationToken)
    {
        if (!EnumText.TryParse<ElementKind>(kindText.Trim().ToLowerInvariant(), out var kind) || string.IsNullOrWhiteSpace(slug))
        {
            return ElementLookup.Missing;
        }

        var requested = slug.Trim().ToLowerInvariant();
        if (reference.ElementBySlug(kind, requested) is { } element)
        {
            return new ElementLookup(element, null);
        }

        // Quelques dizaines d'anciens noms en tout : la règle de slug s'applique en mémoire.
        var aliases = await database.ElementAliases
            .AsNoTracking()
            .Where(alias => alias.Element!.Kind == kind && alias.Source != AliasSource.French)
            .Select(alias => new { alias.ElementId, alias.Alias })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var renamed = aliases
            .Where(alias => reference.ElementsById.TryGetValue(alias.ElementId, out var current)
                && string.Equals(FormerSlug(current, alias.Alias), requested, StringComparison.Ordinal))
            .Select(alias => reference.ElementsById[alias.ElementId])
            .Distinct()
            .Take(2)
            .ToList();
        return renamed.Count == 1 ? new ElementLookup(null, renamed[0].Slug) : ElementLookup.Missing;
    }

    /// <summary>Slug courant dont la part tirée du nom est remplacée par celle de l'ancien nom.</summary>
    internal static string FormerSlug(ElementEntry current, string formerName)
    {
        var slug = current.Slug;
        var nameSlug = ElementCatalog.Slug(current.Name);
        var formerSlug = ElementCatalog.Slug(formerName);
        var prefix = slug.Length - nameSlug.Length;
        if (slug.EndsWith(nameSlug, StringComparison.Ordinal) && (prefix == 0 || slug[prefix - 1] == '-'))
        {
            return string.Concat(slug.AsSpan(0, prefix), formerSlug);
        }

        return slug.StartsWith(nameSlug, StringComparison.Ordinal) && slug.Length > nameSlug.Length && slug[nameSlug.Length] == '-'
            ? string.Concat(formerSlug, slug.AsSpan(nameSlug.Length))
            : formerSlug;
    }
}
