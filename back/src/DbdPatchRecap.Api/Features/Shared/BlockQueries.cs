using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Infrastructure.Persistence;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>Filtres de blocs communs aux points d'accès.</summary>
internal static class BlockQueries
{
    /// <summary>Rôles exclus de l'historique d'un élément et de sa date de première apparition (docs/api.md).</summary>
    public static readonly BlockRole[] HistoryExcludedRoles = [BlockRole.PtbDelta, BlockRole.KnownIssue, BlockRole.Meta];

    /// <summary>Blocs des révisions courantes des notes : une révision remplacée ne compte plus.</summary>
    public static IQueryable<ChangeBlock> Current(this RecapDbContext database) =>
        database.ChangeBlocks.Where(block => block.SourceNote!.SupersededById == null);

    /// <summary>
    /// Blocs qui décrivent le patch lui-même : hors annonces PTB-to-Live, deltas contre la PTB
    /// redondants avec la note live (ADR 0005). Base du récap, de l'état net et de la fiche.
    /// </summary>
    public static IQueryable<ChangeBlock> Eligible(this RecapDbContext database) =>
        database.Current().Where(block => !database.PatchNotes.Any(link =>
            link.PatchId == block.PatchId && link.SourceNoteId == block.SourceNoteId && link.Kind == NoteKind.PtbToLive));
}
