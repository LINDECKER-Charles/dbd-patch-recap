namespace DbdPatchRecap.Api.Options;

/// <summary>Section <c>Media</c> : visuels de Behaviour, en développement seulement (ADR 0007).</summary>
internal sealed class MediaOptions
{
    public const string SectionName = "Media";

    /// <summary>Préfixe des URL d'image, servi par le conteneur web depuis le fonds monté.</summary>
    public const string UrlPrefix = "/media/";

    public bool Enabled { get; set; }
}
