namespace DbdPatchRecap.Api.Options;

/// <summary>Section <c>Cors</c>.</summary>
internal sealed class CorsOptions
{
    public const string SectionName = "Cors";

    /// <summary>Origines séparées par des virgules ; vide : liste de développement.</summary>
    public string? AllowedOrigins { get; set; }
}
