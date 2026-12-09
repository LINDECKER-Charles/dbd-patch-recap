namespace DbdPatchRecap.Api.Options;

/// <summary>Section <c>Media</c> : visuels de Behaviour, servis par l'image web (ADR 0016).</summary>
internal sealed class MediaOptions
{
    public const string SectionName = "Media";

    /// <summary>Préfixe des URL d'image, servi par le conteneur web depuis ses copies dérivées.</summary>
    public const string UrlPrefix = "/media/";

    public bool Enabled { get; set; }
}
