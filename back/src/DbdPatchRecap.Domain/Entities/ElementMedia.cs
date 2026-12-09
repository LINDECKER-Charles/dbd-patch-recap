namespace DbdPatchRecap.Domain.Entities;

/// <summary>Chemins relatifs au fonds <c>dbd-assets/assets</c>. Aucun visuel n'est stocké (ADR 0007).</summary>
public sealed record ElementMedia
{
    public static readonly ElementMedia None = new();

    public string? Icon { get; init; }

    public string? Portrait { get; init; }

    public string? Render { get; init; }

    public string? RenderAlt { get; init; }

    public string? Background { get; init; }

    public string? BackgroundAlt { get; init; }

    public string? Keyart { get; init; }

    public string? Logo { get; init; }

    public IReadOnlyList<string> Views { get; init; } = [];

    public bool Equals(ElementMedia? other) =>
        other is not null
        && Icon == other.Icon
        && Portrait == other.Portrait
        && Render == other.Render
        && RenderAlt == other.RenderAlt
        && Background == other.Background
        && BackgroundAlt == other.BackgroundAlt
        && Keyart == other.Keyart
        && Logo == other.Logo
        && Views.SequenceEqual(other.Views, StringComparer.Ordinal);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Icon);
        hash.Add(Portrait);
        hash.Add(Render);
        hash.Add(Keyart);
        hash.Add(Views.Count);
        return hash.ToHashCode();
    }
}
