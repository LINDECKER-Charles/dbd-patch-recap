namespace DbdPatchRecap.Domain.Enums;

public enum ElementLinkKind
{
    /// <summary>Rattachement structurel : propriétaire puis sous-élément.</summary>
    Path,

    /// <summary>Citation libre, sans valeur structurelle (correctifs).</summary>
    Mention,
}
