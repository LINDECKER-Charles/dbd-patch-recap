using System.Text;
using DbdPatchRecap.Ingestion.Analysis;

namespace DbdPatchRecap.Ingestion.Markup;

/// <summary>
/// BBCode → arbre de titres, items et paragraphes, en un passage (parseur-steam.md §4.2) : une pile
/// de titres, une pile d'items par profondeur de liste, une ligne logique accumulée.
/// </summary>
internal sealed class NoteTreeBuilder
{
    private const int PseudoMaxLength = 90;
    private const int IntroMaxLength = 60;

    private static readonly HashSet<string> BlockTags =
        ["p", "h1", "h2", "h3", "h4", "h5", "h6", "list", "olist", "*", "hr", "table", "tr", "td", "th", "quote", "code", "previewyoutube", "video", "img"];

    private readonly NoteNode root = new(NodeKind.Root, string.Empty);
    private readonly List<NoteNode> headings = [];
    private readonly List<NoteNode?> items = [];
    private readonly Stack<int> openHeadings = new();
    private LineAccumulator line = new();
    private LineKind kind = LineKind.None;
    private int listDepth;
    private int bold;
    private int italic;
    private int dropped;

    /// <summary>Dernier paragraphe, s'il peut introduire la liste qui le suivrait immédiatement.</summary>
    private NoteNode? intro;

    /// <summary>Paragraphe qui introduit la liste ouverte : parent de ses items de premier niveau.</summary>
    private NoteNode? introduced;

    private NoteTreeBuilder() => headings.Add(root);

    private enum LineKind
    {
        None,
        Paragraph,
        Heading,
        Item,

        /// <summary>Ligne qui suit la première d'un item : enfant de cet item.</summary>
        Continuation,
    }

    public static NoteNode Build(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var builder = new NoteTreeBuilder();
        foreach (var token in BbCodeTokenizer.Tokenize(source))
        {
            builder.Consume(token);
        }

        builder.Flush();
        DemoteWeakPseudoHeadings(builder.root);
        return builder.root;
    }

    private NoteNode Anchor => headings[^1];

    private void Consume(BbToken token)
    {
        if (token.Kind == TokenKind.Text)
        {
            ConsumeText(token.Value);
            return;
        }

        var opening = token.Kind == TokenKind.Open;
        switch (token.Value)
        {
            case "previewyoutube" or "video":
                dropped = Math.Max(dropped + (opening ? 1 : -1), 0);
                return;
            case "b" or "u":
                bold = Math.Max(bold + (opening ? 1 : -1), 0);
                return;
            case "i":
                italic = Math.Max(italic + (opening ? 1 : -1), 0);
                return;
            case var name when !BlockTags.Contains(name):
                return;
            case "img":
                intro = null;
                ConsumeImage(opening, token.Attribute);
                return;
            case ['h', var digit]:
                ConsumeHeading(opening, digit - '0');
                return;
            case "list" or "olist":
                ConsumeList(opening);
                return;
            case "*":
                Flush();
                kind = opening ? LineKind.Item : ListOrNone(LineKind.None);
                return;
            case "p":
                ConsumeParagraph(opening);
                return;
            default:
                Flush();
                intro = null;
                return;
        }
    }

    private void ConsumeText(string text)
    {
        if (dropped > 0)
        {
            return;
        }

        var parts = text.Split('\n');
        for (var index = 0; index < parts.Length; index++)
        {
            if (index > 0)
            {
                var current = kind;
                if (current == LineKind.Heading)
                {
                    line.Add(" ", false, false);
                    line.Add(parts[index], bold > 0, italic > 0);
                    continue;
                }

                Flush();
                if (current == LineKind.Item)
                {
                    kind = LineKind.Continuation;
                }
            }

            line.Add(parts[index], bold > 0, italic > 0);
        }
    }

    private void ConsumeImage(bool opening, string attribute)
    {
        if (!opening)
        {
            dropped = Math.Max(dropped - 1, 0);
            return;
        }

        Flush();
        Anchor.Append(new NoteNode(NodeKind.Image, attribute));
        // [img]URL[/img] : le contenu est une adresse, pas du texte.
        dropped++;
    }

    private void ConsumeHeading(bool opening, int level)
    {
        Flush();
        if (opening)
        {
            openHeadings.Push(level);
            kind = LineKind.Heading;
            return;
        }

        if (openHeadings.Count > 0)
        {
            Flush(LineKind.Heading);
            openHeadings.Pop();
        }

        kind = listDepth > 0 && items.Count > 0 ? LineKind.Item : LineKind.None;
        bold = 0;
        italic = 0;
    }

    private void ConsumeList(bool opening)
    {
        Flush();
        if (opening)
        {
            if (listDepth == 0)
            {
                introduced = intro;
            }

            listDepth++;
        }
        else
        {
            listDepth = Math.Max(listDepth - 1, 0);
            Truncate(items, listDepth);
            if (listDepth == 0)
            {
                introduced = null;
            }
        }

        intro = null;

        kind = ListOrNone(LineKind.None);
    }

    private void ConsumeParagraph(bool opening)
    {
        if (opening)
        {
            // Premier paragraphe d'un item : il reste la ligne de l'item.
            if (kind == LineKind.Item && line.IsEmpty)
            {
                return;
            }

            Flush();
            kind = ListOrNone(LineKind.Paragraph);
            return;
        }

        Flush();
        kind = ListOrNone(LineKind.None);
    }

    private LineKind ListOrNone(LineKind outsideList) => listDepth > 0 ? LineKind.Continuation : outsideList;

    private void Flush(LineKind? forced = null)
    {
        var (text, allBold, allItalic, prefix) = line.Complete();
        var lineKind = forced ?? (kind == LineKind.None ? LineKind.Paragraph : kind);
        line = new LineAccumulator();
        if (text.Length == 0)
        {
            return;
        }

        intro = null;
        if (lineKind == LineKind.Heading)
        {
            PushHeading(new NoteNode(NodeKind.Heading, text)
            {
                Level = openHeadings.Count > 0 ? openHeadings.Peek() : 1,
                AllBold = allBold,
                BoldPrefix = prefix,
            });
            return;
        }

        if (lineKind == LineKind.Item || (lineKind == LineKind.Continuation && listDepth > 0))
        {
            AddItem(lineKind, text, allBold, allItalic, prefix);
            return;
        }

        if (IsPseudoHeading(text, allBold))
        {
            var formatted = allBold || IsCapitals(text);
            PushHeading(new NoteNode(NodeKind.Pseudo, text)
            {
                Level = RealLevel() + (formatted ? 0.5 : 0.75),
                IsLabelPseudo = !formatted,
                AllBold = allBold,
                BoldPrefix = prefix,
            });
            return;
        }

        var paragraph = new NoteNode(NodeKind.Paragraph, text) { BoldPrefix = prefix, AllBold = allBold, AllItalic = allItalic };
        Anchor.Append(paragraph);
        intro = MayIntroduceList(text) ? paragraph : null;
    }

    private void AddItem(LineKind lineKind, string text, bool allBold, bool allItalic, string prefix)
    {
        var depth = Math.Max(listDepth, 1);
        var node = new NoteNode(NodeKind.Item, text) { Depth = depth, BoldPrefix = prefix, AllBold = allBold, AllItalic = allItalic };
        NoteNode parent;
        if (lineKind == LineKind.Continuation && items.Count >= depth && items[depth - 1] is { } owner)
        {
            parent = owner;
            node.Depth = depth + 1;
        }
        else if (depth > 1 && items.Count >= depth - 1 && items[depth - 2] is { } enclosing)
        {
            parent = enclosing;
        }
        else
        {
            parent = depth == 1 ? introduced ?? Anchor : Anchor;
        }

        parent.Append(node);
        if (lineKind != LineKind.Item)
        {
            return;
        }

        Truncate(items, depth - 1);
        while (items.Count < depth - 1)
        {
            items.Add(null);
        }

        items.Add(node);
    }

    private void PushHeading(NoteNode node)
    {
        while (headings.Count > 1
            && (headings[^1].Level >= node.Level || (node.Kind == NodeKind.Heading && headings[^1].Kind == NodeKind.Pseudo)))
        {
            headings.RemoveAt(headings.Count - 1);
        }

        Anchor.Append(node);
        headings.Add(node);
    }

    private double RealLevel()
    {
        for (var index = headings.Count - 1; index >= 0; index--)
        {
            if (headings[index].Kind == NodeKind.Heading)
            {
                return headings[index].Level;
            }
        }

        return 0;
    }

    private static bool IsPseudoHeading(string text, bool allBold)
    {
        if (text.Length > PseudoMaxLength)
        {
            return false;
        }

        if (text[^1] is '.' or '!' or '?' or ',' && !text.EndsWith("...", StringComparison.Ordinal))
        {
            return false;
        }

        return allBold || IsCapitals(text) || (SectionRules.IsCategoryLabel(text) && WordCount(text) <= 4);
    }

    /// <summary>
    /// Paragraphe qui peut introduire la liste qui le suit (ADR 0003) : phrase terminée par « : » ou nom court (« Autodidact: »,
    /// « Under specific scenarios… including: » 8.6.0, « [i]Compound Thirty-Three[/i] » 8.0.0). L'analyse décide si le
    /// paragraphe et sa liste forment un bloc ou s'ils se séparent.
    /// </summary>
    private static bool MayIntroduceList(string text) =>
        text.EndsWith(':') || (text.Length <= IntroMaxLength && text[^1] is not ('.' or '!' or '?'));

    private static bool IsCapitals(string text)
    {
        var letters = text.Where(char.IsAsciiLetter).ToArray();
        return letters.Length >= 4 && letters.All(char.IsAsciiLetterUpper) && WordCount(text) <= 6;
    }

    private static int WordCount(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>
    /// Un libellé sans mise en forme n'est un titre que s'il est suivi d'une liste ; sinon il redevient
    /// un paragraphe et ses enfants remontent (« Adjusted certain matchmaking values », 1.0.2).
    /// </summary>
    private static void DemoteWeakPseudoHeadings(NoteNode node)
    {
        for (var index = 0; index < node.Children.Count; index++)
        {
            var child = node.Children[index];
            var weak = child is { Kind: NodeKind.Pseudo, IsLabelPseudo: true, AllBold: false }
                && !child.Text.EndsWith(':')
                && (child.Children.Count == 0 || child.Children[0].Kind != NodeKind.Item);
            if (!weak)
            {
                DemoteWeakPseudoHeadings(child);
                continue;
            }

            child.Kind = NodeKind.Paragraph;
            child.Unwrap();
        }
    }

    private static void Truncate<T>(List<T> list, int count)
    {
        if (list.Count > count)
        {
            list.RemoveRange(count, list.Count - count);
        }
    }

    /// <summary>Segments d'une ligne logique avec leur mise en forme.</summary>
    private sealed class LineAccumulator
    {
        private readonly List<(string Text, bool Bold, bool Italic)> segments = [];

        public bool IsEmpty => NoteText.Clean(string.Concat(segments.Select(segment => segment.Text))).Length == 0;

        public void Add(string text, bool isBold, bool isItalic)
        {
            if (text.Length > 0)
            {
                segments.Add((text, isBold, isItalic));
            }
        }

        public (string Text, bool AllBold, bool AllItalic, string BoldPrefix) Complete()
        {
            var text = NoteText.Clean(string.Concat(segments.Select(segment => segment.Text)));
            var visible = segments.Where(segment => !string.IsNullOrWhiteSpace(segment.Text)).ToList();
            var allBold = visible.Count > 0 && visible.TrueForAll(segment => segment.Bold);
            var allItalic = visible.Count > 0 && visible.TrueForAll(segment => segment.Italic);
            return (text, allBold, allItalic, visible.Count > 0 && visible[0].Bold ? BoldPrefix() : string.Empty);
        }

        private string BoldPrefix()
        {
            var prefix = new StringBuilder();
            foreach (var (text, isBold, _) in segments)
            {
                if (string.IsNullOrWhiteSpace(text) && prefix.Length == 0)
                {
                    continue;
                }

                if (!isBold)
                {
                    break;
                }

                prefix.Append(text);
            }

            return NoteText.Clean(prefix.ToString());
        }
    }
}
