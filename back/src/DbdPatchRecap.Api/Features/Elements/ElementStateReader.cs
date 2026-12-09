using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Features.Elements;

/// <summary>Texte complet d'un élément, avec le bloc qui le porte.</summary>
internal sealed record KnownState(PatchEntry Patch, long BlockId, IReadOnlyList<string> Lines)
{
    public string Text => string.Join('\n', Lines);
}

/// <summary>Bloc <c>change</c> live, non différé, dont l'élément est la cible (dernier du chemin).</summary>
internal sealed record TargetChange(long BlockId, PatchEntry Patch);

/// <summary>Raison d'un texte absent (docs/api.md, « Raisons d'absence »).</summary>
internal enum StateGap
{
    Introduced,
    Undocumented,
    Outdated,
}

/// <summary>Texte retenu pour une fenêtre de patchs, ou la raison de son absence.</summary>
internal sealed record StateResolution(KnownState? State, StateGap? Gap);

/// <summary>
/// Textes complets live d'un élément (ADR 0006) et changements qui peuvent les périmer. Règle « texte
/// périmé » : un texte ne vaut que tant qu'aucun <see cref="TargetChange"/> d'un patch postérieur, le
/// bloc porteur excepté, n'est publié dans la même fenêtre. Le dernier texte de la fenêtre décide seul :
/// un texte plus ancien serait périmé lui aussi.
/// </summary>
internal sealed class StateTimeline(IReadOnlyList<KnownState> states, IReadOnlyList<TargetChange> changes)
{
    public StateResolution Latest(Func<PatchEntry, bool> window)
    {
        ArgumentNullException.ThrowIfNull(window);
        var state = states.LastOrDefault(candidate => window(candidate.Patch));
        if (state is null)
        {
            return new StateResolution(null, StateGap.Undocumented);
        }

        var superseded = changes.Any(change =>
            change.BlockId != state.BlockId && change.Patch.Order > state.Patch.Order && window(change.Patch));
        return superseded ? new StateResolution(null, StateGap.Outdated) : new StateResolution(state, null);
    }
}

/// <summary>
/// Lit la <see cref="StateTimeline"/> d'un élément, canal live seulement : ni PTB, ni deltas ou
/// correctifs PTB, ni annonces PTB-to-Live. Deux requêtes légères (aucune ligne de bloc chargée).
/// </summary>
internal sealed class ElementStateReader(RecapDbContext database)
{
    public async Task<StateTimeline> ReadAsync(long elementId, ReferenceData reference, CancellationToken cancellationToken)
    {
        var stateRows = await (
                from state in database.ElementStates.AsNoTracking()
                join block in database.Eligible() on state.BlockId equals block.Id
                where state.ElementId == elementId && block.Role == BlockRole.Change && block.Patch!.Channel == Channel.Live
                select new StateRow(state.Id, state.PatchId, state.BlockId, state.Lines, block.SourceNote!.PublishedAt, block.SourceNoteId, block.Ordinal))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var changeRows = await database.Eligible()
            .AsNoTracking()
            .Where(block =>
                block.Role == BlockRole.Change
                && !block.Deferred
                && block.Patch!.Channel == Channel.Live
                && block.Elements.Any(link =>
                    link.ElementId == elementId
                    && link.Link == ElementLinkKind.Path
                    && !block.Elements.Any(other => other.Link == ElementLinkKind.Path && other.Position > link.Position)))
            .Select(block => new ChangeRow(block.Id, block.PatchId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var states = stateRows
            .Where(row => reference.PatchesById.ContainsKey(row.PatchId))
            .Select(row => (Row: row, Patch: reference.PatchesById[row.PatchId]))
            .OrderBy(entry => entry.Patch.Order)
            .ThenBy(entry => entry.Row.PublishedAt)
            .ThenBy(entry => entry.Row.SourceNoteId)
            .ThenBy(entry => entry.Row.Ordinal)
            .ThenBy(entry => entry.Row.Id)
            .Select(entry => new KnownState(entry.Patch, entry.Row.BlockId, entry.Row.Lines))
            .ToList();
        var changes = changeRows
            .Where(row => reference.PatchesById.ContainsKey(row.PatchId))
            .Select(row => new TargetChange(row.BlockId, reference.PatchesById[row.PatchId]))
            .ToList();
        return new StateTimeline(states, changes);
    }

    private sealed record StateRow(long Id, long PatchId, long BlockId, List<string> Lines, DateTimeOffset PublishedAt, long SourceNoteId, int Ordinal);

    private sealed record ChangeRow(long BlockId, long PatchId);
}
