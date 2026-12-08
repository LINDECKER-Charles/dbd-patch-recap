using DbdPatchRecap.Domain.Enums;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>
/// Zone PTB d'une suite de titres frères (ADR 0005, parseur-steam.md §5.5). Un titre « Changes from PTB » vide, ou placé
/// après un « Bug Fixes » de même niveau, n'est que l'en-tête de ce qui suit : les titres frères suivants décrivent encore
/// la PTB, jusqu'à « Known Issues » ou un titre de planning. Un « Bug Fixes » de la zone devient <see cref="BlockRole.PtbFix"/>.
/// </summary>
internal sealed class PtbZone
{
    private bool bugfixSeen;
    private BlockRole? role;

    /// <summary>Rôle que la zone impose au titre frère qui s'ouvre, <c>null</c> hors zone.</summary>
    public BlockRole? RoleOf(SectionMatch? match) =>
        role is null || match?.Role is BlockRole.KnownIssue or BlockRole.Meta ? null
        : match?.Role is BlockRole.Bugfix or BlockRole.PtbFix ? BlockRole.PtbFix
        : role;

    /// <summary>Le titre frère est passé : il ouvre ou ferme la zone.</summary>
    /// <param name="empty">Le titre n'a aucun contenu propre.</param>
    public void Pass(SectionMatch? match, bool empty)
    {
        switch (match?.Role)
        {
            case BlockRole.KnownIssue or BlockRole.Meta:
                role = null;
                break;
            case BlockRole.Bugfix:
                bugfixSeen = true;
                break;
            case BlockRole.PtbDelta or BlockRole.PtbFix when role is null && (bugfixSeen || empty):
                role = match.Role;
                break;
        }
    }
}
