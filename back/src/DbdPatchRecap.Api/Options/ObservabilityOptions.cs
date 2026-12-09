namespace DbdPatchRecap.Api.Options;

/// <summary>Section <c>Observability</c> : étiquettes des journaux, injectées par le déploiement.</summary>
internal sealed class ObservabilityOptions
{
    public const string SectionName = "Observability";

    public string Environment { get; set; } = "development";

    public string Version { get; set; } = "local";
}
