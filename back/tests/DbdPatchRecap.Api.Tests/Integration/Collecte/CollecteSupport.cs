using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Ingestion.Abstractions;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Api.Tests.Integration.Collecte;

/// <summary>Flux Steam simulé : les plus récentes d'abord, <c>enddate</c> inclusif ; chaque appel est relevé.</summary>
internal sealed class FakeSteam(params RawNote[] feed) : ISteamNewsClient
{
    public List<(DateTimeOffset? Before, int Count)> Calls { get; } = [];

    public Task<IReadOnlyList<RawNote>> GetAnnouncementsAsync(DateTimeOffset? before, int count, CancellationToken cancellationToken)
    {
        Calls.Add((before, count));
        IReadOnlyList<RawNote> page = [.. feed.Where(note => before is null || note.PublishedAt <= before).OrderByDescending(note => note.PublishedAt).Take(count)];
        return Task.FromResult(page);
    }
}

/// <summary>Magasin qui délègue tout ; une méthode redéfinie simule une panne au point voulu.</summary>
internal class DelegatingIngestionStore(IIngestionStore inner) : IIngestionStore
{
    public Task<T> ExecuteAtomicallyAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) =>
        inner.ExecuteAtomicallyAsync(work, cancellationToken);

    public Task<ArchiveOutcome> ArchiveAsync(RawNote note, CancellationToken cancellationToken) => inner.ArchiveAsync(note, cancellationToken);

    public Task RecordAliasAsync(long sourceNoteId, string externalId, CancellationToken cancellationToken) =>
        inner.RecordAliasAsync(sourceNoteId, externalId, cancellationToken);

    public IAsyncEnumerable<ArchivedNote> StreamCurrentNotesAsync(CancellationToken cancellationToken) => inner.StreamCurrentNotesAsync(cancellationToken);

    public Task<DateTimeOffset?> GetOldestPublicationAsync(CancellationToken cancellationToken) => inner.GetOldestPublicationAsync(cancellationToken);

    public Task<CatalogSnapshot> LoadCatalogAsync(CancellationToken cancellationToken) => inner.LoadCatalogAsync(cancellationToken);

    public Task<IReadOnlyList<KnownPatch>> LoadPatchesAsync(CancellationToken cancellationToken) => inner.LoadPatchesAsync(cancellationToken);

    public Task ReplaceDerivedAsync(ParsedNote note, CancellationToken cancellationToken) => inner.ReplaceDerivedAsync(note, cancellationToken);

    public virtual Task ReplaceArchiveDerivedAsync(int parserVersion, IReadOnlyList<ParsedNote> notes, CancellationToken cancellationToken) =>
        inner.ReplaceArchiveDerivedAsync(parserVersion, notes, cancellationToken);

    public Task<bool> NeedsReparseAsync(int parserVersion, CancellationToken cancellationToken) => inner.NeedsReparseAsync(parserVersion, cancellationToken);

    public Task<long> StartRunAsync(IngestionRunKind kind, CancellationToken cancellationToken) => inner.StartRunAsync(kind, cancellationToken);

    public Task CompleteRunAsync(long runId, RunTally tally, string? failure, CancellationToken cancellationToken) =>
        inner.CompleteRunAsync(runId, tally, failure, cancellationToken);

    public Task<int> CloseInterruptedRunsAsync(CancellationToken cancellationToken) => inner.CloseInterruptedRunsAsync(cancellationToken);
}

/// <summary>Annonces et résultats d'analyse minimaux pour les tests de collecte.</summary>
internal static class CollecteNotes
{
    public const string BugfixContent = "[h2]Bug Fixes[/h2][list][*]Fixed an issue that caused the game to crash when leaving a lobby.[/list]";

    public static RawNote Bugfix(string externalId, string version, DateTimeOffset publishedAt) =>
        new(SourceKind.Steam, externalId, $"{version} | Bugfix Patch", $"https://store.steampowered.com/news/app/381210/view/{externalId}", publishedAt, BugfixContent, ["patchnotes"]);

    public static ParsedNote Parsed(
        long sourceNoteId,
        string version,
        IReadOnlyList<ElementLink> path,
        IReadOnlyList<DiscoveredElement> discovered,
        IReadOnlyList<ElementAliasSignal>? aliases = null) =>
        new(
            sourceNoteId,
            ParserVersion: 1,
            Patches: [new ParsedPatch(GameVersion.Parse(version), Channel.Live, PatchType.Bugfix, null, null, new DateOnly(2026, 12, 1), true, NoteKind.Main, Primary: true)],
            Sections: [new ParsedSection(1, null, "Perks", ["Perks"], BlockRole.Change, Category.Perks, null)],
            Blocks:
            [
                new ParsedBlock(
                    1, 1, BlockRole.Change, Category.Perks, null, [Nature.Unclassified], ["section_update"], null, false, false,
                    [new ParsedLine(0, 0, "Changed something.", LineStatus.Unknown, null, false, false)],
                    path,
                    []),
            ],
            ElementStates: [],
            DiscoveredElements: discovered)
        {
            Aliases = aliases ?? [],
        };
}
