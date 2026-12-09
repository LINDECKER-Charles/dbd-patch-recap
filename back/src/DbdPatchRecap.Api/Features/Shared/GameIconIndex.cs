using System.Collections.Frozen;
using System.Text.Json;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>Icône extraite du jeu : chemin relatif au fonds <c>dbd-assets/assets</c>.</summary>
internal sealed record GameIcon(ElementKind Kind, string Name, Role? Role, string? OwnerKey, string Path);

/// <summary>
/// Icônes du jeu (<c>tools/catalog/icons.seed.json</c>, embarqué ; ADR 0013) : perks, add-ons, objets et offrandes,
/// glyphes sans cadre. Un élément y trouve son icône par son type et son nom, dans le périmètre de son tueur :
/// <list type="number">
/// <item>noms de même forme lâche (<see cref="NameNormalizer.Loose"/>), sinon, hors perks, graphies voisines
/// (<see cref="SpellingVariants"/> : « Mouldy Electrode » pour « Moldy Electrode ») ;</item>
/// <item>périmètre : les icônes de son tueur s'il en a, sinon celles sans propriétaire, jamais celles d'un autre
/// tueur ; un rôle connu des deux côtés doit concorder ;</item>
/// <item>une seule image possible, sinon aucune.</item>
/// </list>
/// </summary>
internal sealed class GameIconIndex
{
    public const int SupportedFormat = 1;

    private const string ResourceName = "DbdPatchRecap.Api.icons.seed.json";

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    private readonly FrozenDictionary<(ElementKind Kind, string Loose), GameIcon[]> _byName;
    private readonly FrozenDictionary<ElementKind, GameIcon[]> _byKind;

    public GameIconIndex(IEnumerable<GameIcon> icons)
    {
        ArgumentNullException.ThrowIfNull(icons);
        var all = icons.ToList();
        _byName = all.GroupBy(icon => (icon.Kind, LooseName(icon.Name))).ToFrozenDictionary(group => group.Key, group => group.ToArray());
        _byKind = all.GroupBy(icon => icon.Kind).ToFrozenDictionary(group => group.Key, group => group.ToArray());
    }

    public int Count => _byKind.Values.Sum(icons => icons.Length);

    /// <summary>Index embarqué dans l'assemblage ; un fichier absent ou d'un autre format arrête le démarrage.</summary>
    public static GameIconIndex Load()
    {
        using var stream = typeof(GameIconIndex).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Ressource {ResourceName} absente de l'assemblage.");
        var document = JsonSerializer.Deserialize<GameIconDocument>(stream, Options)
            ?? throw new InvalidDataException("Index d'icônes vide.");
        if (document.Format != SupportedFormat)
        {
            throw new InvalidDataException($"Format d'index d'icônes {document.Format} non pris en charge (attendu : {SupportedFormat}).");
        }

        return new GameIconIndex(document.Icons.Select(ToIcon));
    }

    /// <param name="killerKey">Clé du tueur propriétaire de l'élément, <c>null</c> sans tueur.</param>
    public string? PathOf(ElementKind kind, string name, Role? role, string? killerKey)
    {
        ArgumentNullException.ThrowIfNull(name);
        var named = InScope(_byName.GetValueOrDefault((kind, LooseName(name))) ?? [], role, killerKey);
        if (named.Count > 0 || kind == ElementKind.Perk)
        {
            return SinglePath(named);
        }

        var variants = InScope(_byKind.GetValueOrDefault(kind) ?? [], role, killerKey).Where(icon => SpellingVariants.Match(name, icon.Name)).ToList();
        return SinglePath(variants);
    }

    private static List<GameIcon> InScope(IReadOnlyCollection<GameIcon> candidates, Role? role, string? killerKey)
    {
        var owned = killerKey is not null && candidates.Any(icon => icon.OwnerKey == killerKey);
        return [.. candidates.Where(icon => (owned ? icon.OwnerKey == killerKey : icon.OwnerKey is null) && (role is null || icon.Role is null || icon.Role == role))];
    }

    private static string? SinglePath(List<GameIcon> candidates) =>
        candidates.Select(icon => icon.Path).Distinct(StringComparer.Ordinal).Take(2).ToList() is [var path] ? path : null;

    private static string LooseName(string name) => NameNormalizer.Loose(NameNormalizer.Normalize(name));

    private static GameIcon ToIcon(GameIconEntry entry) =>
        new(
            EnumText.TryParse<ElementKind>(entry.Kind, out var kind) && kind is ElementKind.Perk or ElementKind.Addon or ElementKind.Item or ElementKind.Offering
                ? kind
                : throw new InvalidDataException($"Icône {entry.Name} : type '{entry.Kind}' non pris en charge."),
            entry.Name,
            entry.Role is null ? null : EnumText.Parse<Role>(entry.Role),
            entry.OwnerKey,
            entry.Path);

    private sealed record GameIconDocument(int Format, IReadOnlyList<GameIconEntry> Icons);

    private sealed record GameIconEntry(string Kind, string Name, string? Role, string? OwnerKey, string Path);
}
