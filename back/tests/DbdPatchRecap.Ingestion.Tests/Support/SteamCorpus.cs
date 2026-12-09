using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Steam;

namespace DbdPatchRecap.Ingestion.Tests.Support;

/// <summary>
/// Corpus Steam complet (réponse <c>GetNewsForApp</c> enregistrée), désigné par la variable
/// <c>DBD_STEAM_CORPUS</c>. Absent du dépôt : les tests qui le lisent sont ignorés sans elle.
/// </summary>
internal static class SteamCorpus
{
    public const string Variable = "DBD_STEAM_CORPUS";

    private static readonly Lazy<IReadOnlyList<ArchivedNote>> Notes = new(Load);

    public static string? FilePath => Environment.GetEnvironmentVariable(Variable) is { Length: > 0 } path && File.Exists(path) ? path : null;

    /// <summary>Annonces dédoublonnées, dans l'ordre de publication, numérotées comme une archive.</summary>
    public static IReadOnlyList<ArchivedNote> Archive => Notes.Value;

    private static IReadOnlyList<ArchivedNote> Load()
    {
        using var stream = File.OpenRead(FilePath ?? throw new InvalidOperationException($"{Variable} non défini."));
        var raw = SteamNewsDocument.ReadAsync(stream, CancellationToken.None).GetAwaiter().GetResult();
        return
        [
            .. SteamDuplicates.Group(raw)
                .Select(group => group.Kept)
                .OrderBy(note => note.PublishedAt)
                .ThenBy(note => note.ExternalId.Length)
                .ThenBy(note => note.ExternalId, StringComparer.Ordinal)
                .Select((note, index) => SteamFixtures.ToArchived(note, index + 1)),
        ];
    }
}

/// <summary>Test ignoré proprement quand <see cref="SteamCorpus.Variable"/> ne désigne pas un fichier.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class CorpusFactAttribute : FactAttribute
{
    public CorpusFactAttribute()
    {
        if (SteamCorpus.FilePath is null)
        {
            Skip = $"{SteamCorpus.Variable} ne désigne aucun fichier : corpus complet non vérifié.";
        }
    }
}
