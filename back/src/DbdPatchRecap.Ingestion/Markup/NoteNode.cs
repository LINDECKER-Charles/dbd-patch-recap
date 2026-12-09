namespace DbdPatchRecap.Ingestion.Markup;

internal enum NodeKind
{
    Root,

    /// <summary>Titre réel <c>[hN]</c>.</summary>
    Heading,

    /// <summary>Ligne de profondeur 0 promue en titre : gras, capitales ou libellé de section connu.</summary>
    Pseudo,

    Item,
    Paragraph,
    Image,
}

/// <summary>Nœud de l'arbre d'une note (parseur-steam.md §4.3).</summary>
internal sealed class NoteNode
{
    public NoteNode(NodeKind kind, string text)
    {
        Kind = kind;
        Text = text;
    }

    public NodeKind Kind { get; set; }

    /// <summary>Texte normalisé (entités décodées, espaces fusionnés) ; source de l'image pour <see cref="NodeKind.Image"/>.</summary>
    public string Text { get; }

    /// <summary>Niveau d'un titre : N pour <c>[hN]</c>, niveau réel + 0,5 ou + 0,75 pour un pseudo-titre.</summary>
    public double Level { get; init; }

    /// <summary>Pseudo-titre issu d'un libellé de section sans mise en forme (niveau + 0,75).</summary>
    public bool IsLabelPseudo { get; init; }

    public int Depth { get; set; }

    /// <summary>Premier segment gras, s'il ouvre la ligne.</summary>
    public string BoldPrefix { get; init; } = string.Empty;

    public bool AllBold { get; init; }

    public bool AllItalic { get; init; }

    public NoteNode? Parent { get; set; }

    public List<NoteNode> Children { get; } = [];

    public bool IsHeadingLike => Kind is NodeKind.Heading or NodeKind.Pseudo;

    public bool IsText => Kind is NodeKind.Item or NodeKind.Paragraph;

    public void Append(NoteNode child)
    {
        child.Parent = this;
        Children.Add(child);
    }

    /// <summary>Rend les enfants au parent, juste après ce nœud : l'ordre du document est conservé.</summary>
    public void Unwrap() => ReleaseFrom(0);

    /// <summary>Rend au parent, juste après ce nœud, les enfants à partir de <paramref name="index"/>.</summary>
    public void ReleaseFrom(int index)
    {
        var parent = Parent ?? throw new InvalidOperationException("La racine n'a pas de parent.");
        var released = Children.GetRange(index, Children.Count - index);
        Children.RemoveRange(index, released.Count);
        foreach (var child in released)
        {
            child.Parent = parent;
        }

        parent.Children.InsertRange(parent.Children.IndexOf(this) + 1, released);
    }

    /// <summary>Nœuds descendants, ordre du document.</summary>
    public IEnumerable<NoteNode> Descendants()
    {
        foreach (var child in Children)
        {
            yield return child;
            foreach (var descendant in child.Descendants())
            {
                yield return descendant;
            }
        }
    }

    public override string ToString() => $"{Kind} {Text}";
}
