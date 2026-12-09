using System.Collections.Frozen;
using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Intervals;
using DbdPatchRecap.Domain.Versions;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>Patch connu, avec sa place dans l'ordre chronologique (date, version, PTB avant live).</summary>
internal sealed class PatchEntry
{
    public required long Id { get; init; }

    public required string Slug { get; init; }

    public required string Version { get; init; }

    public required long VersionSort { get; init; }

    public required Channel Channel { get; init; }

    public required PatchType Type { get; init; }

    public required string? Name { get; init; }

    public required string? ChapterNumber { get; init; }

    public required DateOnly ReleasedOn { get; init; }

    public required bool Complete { get; init; }

    /// <summary>Rang chronologique, 0 pour le plus ancien.</summary>
    public int Order { get; set; }

    public PatchRefDto Ref => field ??= new(Slug, Version, Channel, Type, Name, ReleasedOn);

    public PatchSummaryDto Summary { get; set; } = null!;
}

/// <summary>Élément du référentiel et ce que les notes couvertes en disent.</summary>
internal sealed class ElementEntry
{
    public required long Id { get; init; }

    public required string Key { get; init; }

    public required ElementKind Kind { get; init; }

    public required string Slug { get; init; }

    public required string Name { get; init; }

    public required string? NameFr { get; init; }

    /// <summary>Rôle propre, sans héritage du propriétaire (voir <see cref="Ref"/>).</summary>
    public required Role? Role { get; init; }

    public required long? OwnerId { get; init; }

    public required string? ChapterNumber { get; init; }

    public required ElementMedia Media { get; init; }

    public ElementRefDto Ref { get; set; } = null!;

    /// <summary>Premier patch live qui le rattache structurellement, à défaut premier patch PTB.</summary>
    public PatchEntry? FirstSeen { get; set; }

    /// <summary>Patch live où l'élément apparaît (voir <see cref="ReferenceDataLoader"/>), <c>null</c> s'il n'y est jamais ajouté.</summary>
    public PatchEntry? LiveAppearance { get; set; }

    public PatchEntry? PtbAppearance { get; set; }

    /// <summary>Blocs de rôle <c>change</c> qui le rattachent structurellement.</summary>
    public int ChangeCount { get; set; }
}

/// <summary>
/// Patchs et éléments servis, chargés une fois par version des données : quelques centaines de
/// patchs et quelques milliers d'éléments. Toute <c>PatchRef</c> et toute <c>ElementRef</c> en viennent.
/// </summary>
internal sealed class ReferenceData
{
    private readonly FrozenDictionary<string, PatchEntry> _liveByVersion;
    private readonly FrozenDictionary<(ElementKind Kind, string Slug), ElementEntry> _elementsBySlug;
    private readonly FrozenDictionary<string, ElementEntry> _elementsByKey;
    private readonly ILookup<long, ElementEntry> _children;

    public ReferenceData(long dataVersion, IReadOnlyList<PatchEntry> chronologicalPatches, IReadOnlyList<ElementEntry> elements)
    {
        DataVersion = dataVersion;
        Patches = chronologicalPatches;
        PatchesById = chronologicalPatches.ToFrozenDictionary(patch => patch.Id);
        PatchesBySlug = chronologicalPatches.ToFrozenDictionary(patch => patch.Slug, StringComparer.Ordinal);
        _liveByVersion = chronologicalPatches.Where(patch => patch.Channel == Channel.Live).ToFrozenDictionary(patch => patch.Version, StringComparer.Ordinal);
        LatestLive = chronologicalPatches.LastOrDefault(patch => patch.Channel == Channel.Live);
        ElementsById = elements.ToFrozenDictionary(element => element.Id);
        _elementsBySlug = elements.ToFrozenDictionary(element => (element.Kind, element.Slug));
        _elementsByKey = elements.ToFrozenDictionary(element => element.Key, StringComparer.Ordinal);
        _children = elements.Where(element => element.OwnerId is not null).ToLookup(element => element.OwnerId!.Value);
    }

    public long DataVersion { get; }

    /// <summary>Du plus ancien au plus récent.</summary>
    public IReadOnlyList<PatchEntry> Patches { get; }

    public FrozenDictionary<long, PatchEntry> PatchesById { get; }

    public FrozenDictionary<string, PatchEntry> PatchesBySlug { get; }

    public FrozenDictionary<long, ElementEntry> ElementsById { get; }

    public PatchEntry? LatestLive { get; }

    public PatchEntry? LiveByVersion(GameVersion version) => _liveByVersion.GetValueOrDefault(version.ToString());

    public DateOnly? LiveDateOf(GameVersion version) => LiveByVersion(version)?.ReleasedOn;

    public ElementEntry? ElementBySlug(ElementKind kind, string slug) => _elementsBySlug.GetValueOrDefault((kind, slug));

    public ElementEntry? ElementByKey(string key) => _elementsByKey.GetValueOrDefault(key);

    public IEnumerable<ElementEntry> ChildrenOf(long elementId) => _children[elementId];

    /// <summary>Règle F1 : canal live (et PTB sur demande), date dans l'intervalle, bornes incluses.</summary>
    public IReadOnlyList<PatchEntry> PatchesIn(DateInterval interval, bool includePtb) =>
        [.. Patches.Where(patch => (patch.Channel == Channel.Live || includePtb) && interval.Contains(patch.ReleasedOn))];
}
