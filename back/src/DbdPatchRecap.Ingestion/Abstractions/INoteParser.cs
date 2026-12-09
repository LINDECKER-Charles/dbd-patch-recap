using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Abstractions;

/// <summary>Analyse déterministe d'une révision archivée en sections, blocs, rattachements et états.</summary>
public interface INoteParser
{
    /// <summary>Version des règles ; toute évolution du résultat l'incrémente et justifie un <c>reparse</c>.</summary>
    int Version { get; }

    ParsedNote Parse(ArchivedNote note, ParseContext context);
}
