using System.Numerics;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Steam;

/// <param name="Kept">Annonce archivée.</param>
/// <param name="Discarded">Identifiants des copies écartées, gardés en alias pour la traçabilité.</param>
public sealed record DuplicateGroup(RawNote Kept, IReadOnlyList<string> Discarded);

/// <summary>
/// Copies Steam d'une même annonce (migration du flux, 2016-2018 : tag <c>auto_migrated</c>), parseur-steam.md §1.1.
/// Clé : titre sans blancs de bord et empreinte du contenu. On garde la copie sans <c>auto_migrated</c>, puis la
/// plus ancienne, puis le plus petit identifiant (comparé en nombre : il dépasse 64 bits signés).
/// </summary>
public static class SteamDuplicates
{
    public const string MigratedTag = "auto_migrated";

    /// <summary>Groupes de l'ensemble, dans l'ordre de première apparition de leur clé.</summary>
    public static IReadOnlyList<DuplicateGroup> Group(IEnumerable<RawNote> notes)
    {
        ArgumentNullException.ThrowIfNull(notes);
        return
        [
            .. notes
                .DistinctBy(note => note.ExternalId, StringComparer.Ordinal)
                .GroupBy(note => (Title: note.Title.Trim(), Hash: ContentHash.Sha256Hex(note.Content)))
                .Select(group =>
                {
                    var ordered = group
                        .OrderBy(note => note.Tags.Contains(MigratedTag, StringComparer.Ordinal))
                        .ThenBy(note => note.PublishedAt)
                        .ThenBy(note => NumericId(note.ExternalId))
                        .ToList();
                    return new DuplicateGroup(ordered[0], [.. ordered.Skip(1).Select(note => note.ExternalId)]);
                }),
        ];
    }

    private static BigInteger NumericId(string externalId) =>
        BigInteger.TryParse(externalId, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : BigInteger.MinusOne;
}
