using System.Globalization;
using System.Text.RegularExpressions;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Ingestion.Markup;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>
/// Arbre d'une note → titres et blocs (ADR 0003, parseur-steam.md §5 à §8). Un bloc est une entrée de liste de premier
/// niveau avec ses sous-lignes, un paragraphe isolé, ou un nom d'élément en gras suivi de sa liste. Les sections et les
/// blocs partagent un même compteur de rang : l'ordre des rangs est l'ordre du document.
/// </summary>
internal sealed partial class NoteAnalyzer
{
    private const int MaxHeaderWords = 6;
    private const int MaxDiscoveredWords = 6;
    private const int MaxDiscoveredLength = 48;
    private const string SiblingRule = "section_sibling";
    private const string SentenceRule = "sentence";
    private const string SubjectRule = "subject";
    private const string ListedRule = "listed";
    private const string MentionSingleRule = "mention_single";
    private const string SectionNewRule = "section_new";

    private static readonly HashSet<ElementKind> StatefulKinds = [ElementKind.Perk, ElementKind.Power, ElementKind.Addon, ElementKind.Item, ElementKind.Offering];
    private static readonly HashSet<ElementKind> UncatalogedKinds = [ElementKind.Addon, ElementKind.Item, ElementKind.Offering];
    private static readonly HashSet<ElementKind> GroupKinds = [ElementKind.Perk, ElementKind.Power, ElementKind.Addon, ElementKind.Item, ElementKind.Offering];
    private static readonly HashSet<string> MinorWords = new(StringComparer.Ordinal) { "of", "the", "and", "a", "an", "to", "in", "on", "for", "with", "at", "by", "or", "from", "s" };

    private readonly ElementCatalog catalog;
    private readonly IReadOnlyDictionary<string, int> liveStateLengths;
    private readonly bool hasHeadings;
    private readonly List<ParsedSection> sections = [];
    private readonly List<BlockDraft> blocks = [];
    private int ordinal;

    private NoteAnalyzer(ElementCatalog catalog, IReadOnlyDictionary<string, int> liveStateLengths, bool hasHeadings)
    {
        this.catalog = catalog;
        this.liveStateLengths = liveStateLengths;
        this.hasHeadings = hasHeadings;
    }

    /// <summary>Analyse une note ; les éléments découverts sont ajoutés à <paramref name="catalog"/>.</summary>
    /// <param name="noteRole">Rôle imposé à toute la note (annonce PTB-to-Live : <see cref="BlockRole.PtbDelta"/>, ADR 0005).</param>
    /// <param name="liveStateLengths">Lignes du dernier état live de chaque élément, publié avant la note (§8.1).</param>
    public static NoteAnalysis Analyze(string content, ElementCatalog catalog, BlockRole? noteRole = null, IReadOnlyDictionary<string, int>? liveStateLengths = null)
    {
        var root = NoteTreeBuilder.Build(content);
        var analyzer = new NoteAnalyzer(catalog, liveStateLengths ?? new Dictionary<string, int>(), root.Descendants().Any(node => node.IsHeadingLike));
        analyzer.Walk(root, SectionScope.Root with { Role = noteRole });

        var changeLines = analyzer.blocks
            .Where(block => block.Role is BlockRole.Change or BlockRole.Bugfix)
            .Sum(block => block.Lines.Count(line => line.Describes));
        var newCharacter = analyzer.sections.Any(section => NewCharacterLabel().IsMatch(section.Label));
        return new NoteAnalysis(analyzer.sections, analyzer.blocks, changeLines, newCharacter);
    }

    private void Walk(NoteNode parent, SectionScope scope)
    {
        BlockDraft? previous = null;
        var zone = new PtbZone();

        // Portée des frères suivants : celle du parent, ou celle d'un pseudo-titre vide qui nomme un killer.
        var host = scope;

        // Indices : un paragraphe qui ne garde pas sa liste la rend à ce niveau, juste après lui.
        for (var index = 0; index < parent.Children.Count; index++)
        {
            var child = parent.Children[index];
            if (child.Kind == NodeKind.Image)
            {
                continue;
            }

            if (child.Kind == NodeKind.Heading || (child.Kind == NodeKind.Pseudo && !IsElementGroup(child)) || IsAddonLabelHead(child, host))
            {
                var match = SectionRules.Match(child.Text);
                if (host != scope && EndsSiblingScope(child, match, host))
                {
                    host = scope;
                }

                var inherited = zone.RoleOf(match);
                var section = OpenSection(child, match, inherited is null ? host : host with { Role = SectionScope.Strongest(host.Role, inherited) });
                Walk(child, section);
                var empty = child.Children.TrueForAll(grandchild => grandchild.Kind == NodeKind.Image);
                zone.Pass(match, empty);
                if (empty && child.Kind == NodeKind.Pseudo && SiblingScope(section, host) is { } carried)
                {
                    host = carried;
                }

                previous = null;
                continue;
            }

            if (child.Kind == NodeKind.Paragraph && child.Children.Count > 0 && !KeepsList(child, host))
            {
                child.Unwrap();
            }

            // Groupe d'élément pris pour un titre de libellé (« [i]Friends 'Til the End[/i] », 7.4.0) : sa liste lui
            // appartient, le nom suivant et sa liste (« [i]Batteries Included[/i] ») forment le bloc d'après, comme un
            // autre sujet en gras.
            if (child.Kind == NodeKind.Pseudo && child.Children.Count > 1
                && child.Children.FindIndex(1, grandchild => NamesNextGroup(grandchild, host) || OpensOtherSubject(grandchild, host) || IsLabelParagraph(grandchild)) is var next and > 0)
            {
                child.ReleaseFrom(next);
            }

            if (ForeignTail(child, host) is var foreign and > 0)
            {
                child.ReleaseFrom(foreign);
            }

            // Une note de développeur se lit sous le changement qui la précède.
            if (previous is not null && child.Kind == NodeKind.Paragraph && IsDevNote(child))
            {
                previous.Lines.Add(Line(child, 0, heading: false));
                continue;
            }

            previous = AddBlock(child, host);
        }
    }

    /// <summary>
    /// Sous-lignes finales « Nom: … » qui nomment chacune un autre élément du référentiel, du même type que celui de la
    /// tête (« Remember Me: … » sous « [b]Territorial Imperative[/b] », 7.1.0) : rang de la première, chacune devenant son
    /// propre bloc ; -1 sinon. La description de la tête doit les précéder, et aucune ligne ne doit les suivre : une ligne
    /// qui suivrait n'aurait pas de propriétaire sûr.
    /// </summary>
    private int ForeignTail(NoteNode root, SectionScope scope)
    {
        if (root.Children.Count < 2 || !(root.IsText || root.Kind == NodeKind.Pseudo)
            || HeadOf(root, scope) is not { Name: { } name, Rename: null } head
            || catalog.Resolve(name, scope.DiscoveryKind ?? head.Kind, scope.OwnerKiller(catalog)) is not { Origin: ElementOrigin.Catalog } own)
        {
            return -1;
        }

        var first = root.Children.FindIndex(1, child => NamesOtherOfKind(child, own));
        return first > 0 && root.Children.Skip(first).All(child => NamesOtherOfKind(child, own)) ? first : -1;
    }

    private bool NamesOtherOfKind(NoteNode node, CatalogEntry own) =>
        node.IsText && ColonLabel().Match(node.Text) is { Success: true } label
        && catalog.Resolve(label.Groups["name"].Value, own.Kind) is { Origin: ElementOrigin.Catalog } other
        && other.Kind == own.Kind && other.Key != own.Key;

    /// <summary>
    /// Entrée « Add-Ons » sous un killer dont les sous-lignes nomment chacune un add-on (« Blackened Toenail: … », 6.7.0
    /// sous The Oni) : un titre d'add-ons, chaque sous-ligne son propre bloc.
    /// </summary>
    private bool IsAddonLabelHead(NoteNode node, SectionScope scope) =>
        node.IsText && node.Children.Count > 0 && AddonsOnlyLabel().IsMatch(node.Text.Trim()) && scope.OwnerKiller(catalog) is not null;

    /// <summary>
    /// Pseudo-titre vide qui nomme un killer (« [b]Killer Update - The Trickster[/b] » puis « Summary », « Basekit »,
    /// « Main Event »…, 9.5.0) : ses frères suivants sont son contenu, comme les enfants d'un titre réel. Le lien du
    /// killer porte la règle <c>section_sibling</c>.
    /// </summary>
    private SectionScope? SiblingScope(SectionScope section, SectionScope host)
    {
        if (section.Role is not (null or BlockRole.Change) || section.ElementPath.Count <= host.ElementPath.Count
            || catalog.Find(section.ElementPath[^1].ElementKey)?.Kind != ElementKind.Killer)
        {
            return null;
        }

        return section with { ElementPath = [.. section.ElementPath.SkipLast(1), section.ElementPath[^1] with { Rule = SiblingRule }] };
    }

    /// <summary>
    /// La portée d'un pseudo-titre frère s'arrête au titre réel suivant, à un libellé de rôle (Bug Fixes, Known Issues…),
    /// générique ou de nouveau contenu, ou au pseudo-titre qui nomme un autre élément que ceux de son killer.
    /// </summary>
    private bool EndsSiblingScope(NoteNode node, SectionMatch? match, SectionScope host)
    {
        if (node.Kind == NodeKind.Heading || match is { Role: not BlockRole.Change } or { Generic: true } or { Category: Category.NewContent })
        {
            return true;
        }

        var killer = host.OwnerKiller(catalog);
        return NamedInLabel(node.Text.Trim().TrimEnd(':').Trim()) is { } named && named.Key != killer && named.OwnerKey != killer;
    }

    private SectionScope OpenSection(NoteNode node, SectionMatch? match, SectionScope parent)
    {
        var label = node.Text;
        var normalized = SectionRules.NormalizeLabel(label);
        var role = SectionScope.Strongest(parent.Role, match?.Role);
        var survivorItems = parent.SurvivorItems || SurvivorItemsLabel().IsMatch(normalized);
        var scope = Inherited(parent, match, survivorItems);
        var own = ResolveSectionElement(label, scope, role ?? BlockRole.Change);
        var elementPath = own is null || scope.ElementPath.Any(link => link.ElementKey == own.ElementKey) ? scope.ElementPath : [.. scope.ElementPath, own];
        var owned = (scope with { ElementPath = elementPath }).OwnerKiller(catalog) is not null;

        var topical = match is { Topical: true } ? match.Category : scope.Topical;
        if (owned && match is { Topical: true, Category: Category.Systems or Category.Events } && !GlobalSystemLabel().IsMatch(label))
        {
            // « The Knight - Basekit », « Main Event », « Special Ability: Runner Mode » : la mécanique d'un killer, pas un
            // système ni un mode de jeu. « Bot Improvements » sous « New Killer: The Slasher » (10.0.0) reste un système.
            topical = scope.Topical == Category.NewContent ? Category.NewContent : Category.Killers;
        }
        else if (topical == Category.Items && SpecialItemsLabel().IsMatch(label.Trim()) && scope.OwnerKiller(catalog) is not null)
        {
            // « Special Items: Toys » sous The Terrifier : les objets de son pouvoir, pas des objets de survivant.
            topical = Category.Killers;
        }

        var section = new SectionScope(
            ++ordinal,
            [.. scope.Path, label],
            role,
            topical,
            match is null ? scope.MatchedLabels : [label, .. scope.MatchedLabels],
            elementPath,
            DiscoveryKindOf(normalized) ?? scope.DiscoveryKind,
            KillerLabel().IsMatch(normalized) ? Role.Killer : SurvivorLabel().IsMatch(normalized) ? Role.Survivor : scope.DiscoveryRole,
            scope.KillerScope || TheSomething().IsMatch(normalized),
            survivorItems);

        var (category, topic) = section.Classify(role ?? BlockRole.Change);
        sections.Add(new ParsedSection(section.Ordinal!.Value, scope.Ordinal, label, section.Path, role ?? BlockRole.Change, category, topic));
        return section;
    }

    /// <summary>
    /// Ce que le titre reçoit de son parent. Un titre de correctifs ferme l'annonce « New … » qui l'englobe : ni l'élément
    /// annoncé ni la catégorie nouveau contenu n'atteignent ses correctifs (« New Killer: The Slasher > BUG FIXES »,
    /// 10.0.0). Un premier titre d'objets de survivant ne reçoit pas le killer d'une hiérarchie mal fermée (« Updated
    /// Killer: The Onryo > Toolbox Add-On Updates », 7.1.0), ni ce qui lui appartient.
    /// </summary>
    private SectionScope Inherited(SectionScope parent, SectionMatch? match, bool survivorItems)
    {
        var fixes = match?.Role is BlockRole.Bugfix or BlockRole.PtbFix;
        var dropsKiller = survivorItems && !parent.SurvivorItems;
        if (!fixes && !dropsKiller)
        {
            return parent;
        }

        return parent with
        {
            ElementPath = [.. parent.ElementPath.Where(link => !(fixes && link.Rule == SectionNewRule) && !(dropsKiller && KillerSide(link.ElementKey)))],
            Topical = fixes && parent.Topical == Category.NewContent ? null : parent.Topical,
        };
    }

    /// <summary>Killer, ou élément dont un propriétaire est un killer.</summary>
    private bool KillerSide(string key)
    {
        for (var entry = catalog.Find(key); entry is not null; entry = entry.OwnerKey is { } owner ? catalog.Find(owner) : null)
        {
            if (entry.Kind == ElementKind.Killer)
            {
                return true;
            }
        }

        return false;
    }

    private BlockDraft AddBlock(NoteNode root, SectionScope scope)
    {
        var head = HeadOf(root, scope);
        var header = root.Kind == NodeKind.Pseudo || (root.Children.Count > 0 && head.Name is not null
            && (root.AllBold || WordCount(root.Text) <= MaxHeaderWords || root.Text.EndsWith(':')));
        var lines = Lines(root, header);
        var role = RoleOf(root, scope, lines);
        var own = Resolve(head, scope, role);
        if (head.Bare && own is null && header)
        {
            // Tête nue que rien ne reconnaît : une ligne de description comme les autres.
            header = false;
            lines = Lines(root, header);
            role = RoleOf(root, scope, lines);
        }

        IReadOnlyList<ElementLink> path = own is null || scope.ElementPath.Any(link => link.ElementKey == own.Key)
            ? scope.ElementPath
            : [.. scope.ElementPath, new ElementLink(own.Key, head.Rule ?? (header ? "heading" : "prefix"))];
        if (own is null && role == BlockRole.Change
            && (ListedElements(root, scope) ?? (OwnedSubject(root.Text, scope) is { } subject ? [subject] : null)) is { } named)
        {
            path = [.. scope.ElementPath, .. named];
        }

        var (category, topic) = scope.Classify(role);
        var mentions = Mentions(lines, path);
        if (path.Count == 0 && role == BlockRole.Change && category is not (Category.Systems or Category.Maps)
            && SingleCharacter(mentions, Opening(lines)) is { } character)
        {
            path = character;
            mentions = Mentions(lines, path);
        }

        var (renames, pendingRenames) = Renames(lines, own, head.Rename, scope);

        var block = new BlockDraft
        {
            Ordinal = ++ordinal,
            SectionOrdinal = scope.Ordinal,
            Role = role,
            Category = CategoryOf(role, category, path, mentions),
            Topic = topic,
            Lines = lines,
            // Un add-on cité dans sa phrase n'est pas décrit par elle : pas d'état.
            Own = head.Rule == SentenceRule ? null : own,
            Path = path,
            Mentions = mentions,
            Renames = renames,
            PendingRenames = pendingRenames,
        };
        Classify(block, scope, head.Name is not null && (!head.Bare || own is not null));
        blocks.Add(block);
        return block;
    }

    /// <summary>
    /// Nom porté par la tête d'un bloc : nom du groupe, forme reconnue (gras, préfixe), sujet d'une phrase d'add-on dans une
    /// section d'add-ons, add-on cité dans sa phrase sous son killer, sinon tête nue (<see cref="ElementCandidates.Bare"/>).
    /// </summary>
    private Head HeadOf(NoteNode root, SectionScope scope)
    {
        var rename = ElementCandidates.Rename(root.Text) ?? ElementCandidates.AnnotatedRename(root.Text);
        if (root.Kind == NodeKind.Pseudo)
        {
            // « [b]Counterweight (was Heavy Clutch)[/b] » sous The Hillbilly (7.5.0) : le groupe renommé est un add-on du killer.
            var group = GroupName(root);
            return new Head(group, false, rename, group is not null && rename is { Annotation: true }
                ? AddonHint(root.Text, group, scope, scope.OwnerKiller(catalog), rename)
                : null);
        }

        // « Blind Warrior - White (Wraith) » : l'entrée entière nomme l'add-on (pas « Blind Warrior »), rattaché par ListedElements.
        if (OwnedListing(root, scope) is not null)
        {
            return new Head(null, true, rename);
        }

        var owner = scope.OwnerKiller(catalog);
        if (ElementCandidates.Of(root) is { } named)
        {
            return new Head(
                named, false, rename, AddonHint(root.Text, named, scope, owner, rename), Owner: SuffixOwner(root, named, scope, owner));
        }

        if (scope.DiscoveryKind == ElementKind.Addon && ElementCandidates.AddonSubject(root.Text) is { } subject)
        {
            return new Head(subject, false, rename);
        }

        if (ElementCandidates.Bare(root) is { } bare)
        {
            return new Head(bare, true, rename, AddonHint(root.Text, bare, scope, owner, rename));
        }

        // « Reduced the cooldown reduction effect of the Duct Tape addon to 3s » (10.3.2), sous la section de son killer.
        return owner is not null && scope.DiscoveryKind is null or ElementKind.Addon && ElementCandidates.AddonInSentence(root.Text) is { } cited
            ? new Head(cited, false, rename, ElementKind.Addon, SentenceRule)
            : new Head(null, true, rename);
    }

    /// <summary>
    /// Tête qui désigne un add-on du killer de la section hors d'un titre d'add-ons : marque explicite (« Scarlet Egg
    /// Add-On », 6.7.0 ; « Addon Vorpal Sword: », 8.0.2) ou, juste sous le killer, préfixe texte à tiret (« Mother-Daughter
    /// Ring - the movement speed bonus… », 7.1.0). Le préfixe à deux-points n'en est pas un (« Vampire Form: », « Wolf
    /// Form: », 8.4.0), ni un libellé de pouvoir ou de mécanique (« Killer Power - … »), ni un état du pouvoir
    /// (« Vampire Form - … », « Hidey-Ho Mode - … »). Juste sous le killer, une tête renommée en annotation (« Counterweight
    /// (was Heavy Clutch) », 7.5.0) désigne aussi un add-on.
    /// </summary>
    private static ElementKind? AddonHint(string text, string name, SectionScope scope, string? owner, RenameSignal? rename) =>
        owner is not null && scope.DiscoveryKind is null && !PowerLabel().IsMatch(name) && !MechanicLabel().IsMatch(name) && !PowerState().IsMatch(name)
        && (ElementCandidates.MarksAddon(text)
            || ((ElementCandidates.HasDashPrefix(text) || rename is { Annotation: true }) && scope.ElementPath[^1].ElementKey == owner))
            ? ElementKind.Addon
            : null;

    /// <summary>
    /// Killer en suffixe d'une tête d'add-on (« Original Pain (The Cenobite): », 9.3.0), sous un titre d'add-ons qui n'en
    /// nomme aucun : le propriétaire de l'add-on. Un suffixe qui n'est pas un killer du référentiel (« (Alan Wake) » d'un
    /// perk, rareté) n'en donne pas.
    /// </summary>
    private string? SuffixOwner(NoteNode root, string name, SectionScope scope, string? sectionKiller) =>
        sectionKiller is null && root.Children.Count > 0 && scope.DiscoveryKind == ElementKind.Addon
        && ElementCandidates.OwnedName(root.Text) is { } owned && string.Equals(owned.Name, name, StringComparison.Ordinal)
        && catalog.Resolve(owned.Owner, ElementKind.Killer) is { Kind: ElementKind.Killer } killer
            ? killer.Key
            : null;

    /// <remarks>
    /// Un add-on cité dans sa phrase n'est l'élément que d'un changement, pas d'un correctif ni d'un problème connu. Une tête
    /// qui nomme le killer de son add-on le lui donne (<see cref="OwnedAddon"/>).
    /// </remarks>
    private CatalogEntry? Resolve(Head head, SectionScope scope, BlockRole role) =>
        head.Rule == SentenceRule && role is not (BlockRole.Change or BlockRole.PtbDelta) ? null
        : head.Rename is { Sentence: true } sentence ? catalog.Resolve(sentence.NewName, scope.DiscoveryKind, scope.OwnerKiller(catalog))
        : head.Rename is { Annotation: false } rename ? ResolveOwn(rename.NewName, scope, role, strict: false, head.Kind)
        : head is { Name: { } owned, Owner: { } killer } && role == BlockRole.Change ? OwnedAddon(owned, killer)
        : head.Name is { } name ? ResolveOwn(name, scope, role, strict: head.Bare, head.Kind)
        : null;

    /// <summary>
    /// Entrée réduite au nom d'un élément du référentiel du type que la section attend (« Affected Perks » : « Blood Echo »,
    /// « Vigil », 7.6.0) : chemin vers cet élément, règle <c>listed</c>, sans état. Sous un titre d'add-ons, une entrée
    /// <c>Nom (Killer)</c> (« Affected Add-Ons » : « Rusted Spike (Deathslinger) ») donne [killer, add-on], l'add-on étant
    /// découvert s'il manque.
    /// </summary>
    private List<ElementLink>? ListedElements(NoteNode root, SectionScope scope)
    {
        if (OwnedListing(root, scope) is { } owned)
        {
            return OwnedAddon(owned.Name, owned.Killer.Key) is { } addon
                ?
                [
                    .. scope.ElementPath.Any(link => link.ElementKey == owned.Killer.Key) ? [] : new[] { new ElementLink(owned.Killer.Key, ListedRule) },
                    new ElementLink(addon.Key, ListedRule),
                ]
                : null;
        }

        return root.IsText && root.Children.Count == 0 && scope.DiscoveryKind is { } kind
            && ElementCandidates.Bare(root, leaf: true) is { } name
            && catalog.Resolve(name, kind) is { Origin: ElementOrigin.Catalog } entry && entry.Kind == kind
                ? [new ElementLink(entry.Key, ListedRule)]
                : null;
    }

    /// <summary>Entrée sans sous-lignes <c>Nom (Killer)</c> sous un titre d'add-ons, dont le propriétaire est un killer connu.</summary>
    private (string Name, CatalogEntry Killer)? OwnedListing(NoteNode root, SectionScope scope) =>
        root.IsText && root.Children.Count == 0 && scope.DiscoveryKind == ElementKind.Addon
        && ElementCandidates.OwnedName(root.Text) is { } owned
        && catalog.Resolve(owned.Owner, ElementKind.Killer) is { Kind: ElementKind.Killer } killer
            ? (owned.Name, killer)
            : null;

    /// <summary>Add-on de <paramref name="killer"/> : retrouvé chez lui, adopté s'il était découvert sans propriétaire, sinon découvert.</summary>
    private CatalogEntry? OwnedAddon(string name, string killer)
    {
        var known = catalog.Resolve(name, ElementKind.Addon, killer) is { } found ? Adopt(found, killer, Role.Killer) : null;
        return known is { Kind: ElementKind.Addon } && known.OwnerKey == killer ? known
            : CanDiscover(name, ownerNamed: true) ? catalog.Discover(DisplayName(name), ElementKind.Addon, Role.Killer, killer)
            : null;
    }

    /// <summary>
    /// Add-on découvert sans propriétaire, retrouvé ensuite chez un propriétaire du même camp (« Addons: », 5.1.0, puis sous
    /// son killer ; « Med-kit Addons », sans rôle, puis « Survivor Item Add-on Updates ») : il en prend le propriétaire et le
    /// rôle. Un add-on de survivant ne passe pas à un killer (« Brand New Part » sous un titre de killer mal fermé, 7.1.0).
    /// </summary>
    private CatalogEntry Adopt(CatalogEntry known, string? owner, Role? role) =>
        known is { Origin: ElementOrigin.Discovered, Kind: ElementKind.Addon, OwnerKey: null } && role is { } adoptive
        && (known.Role is null || known.Role == adoptive)
            ? catalog.Adopt(known, owner, adoptive)
            : known;

    /// <summary>
    /// Phrase qui commence par un élément du killer de la section (« Flail can now hit… » sous The Terrifier, 10.3.2 ;
    /// « Night Shroud remains active… » sous The Ghost Face) : chemin [killer, élément], règle <c>subject</c>, sans état.
    /// Un sujet joint à un autre (« Half Egg Shell and Cracked Turtle Egg - … », 7.1.0) ou entre guillemets (« "Flail"
    /// changes: ») ne désigne pas un seul élément ; « "Discipline" - Class III: » est nommé par sa tête.
    /// </summary>
    private ElementLink? OwnedSubject(string text, SectionScope scope)
    {
        var owner = scope.OwnerKiller(catalog);
        if (owner is null || scope.ElementPath[^1].ElementKey != owner || text.StartsWith('"'))
        {
            return null;
        }

        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var count = Math.Min(MaxHeaderWords, words.Length); count > 0; count--)
        {
            var candidate = Possessive().Replace(string.Join(' ', words[..count]).TrimEnd(':', ',', '.'), string.Empty);
            if (catalog.Resolve(candidate, null, owner) is { Kind: ElementKind.Power or ElementKind.Addon or ElementKind.Item } entry && entry.OwnerKey == owner)
            {
                var joined = words[count - 1].EndsWith(',') || (count < words.Length && words[count] is "and" or "&" or "or");
                return joined ? null : new ElementLink(entry.Key, SubjectRule);
            }
        }

        return null;
    }

    /// <summary>
    /// Changement sans chemin dont toutes les mentions désignent un même killer, son pouvoir, ses add-ons ou ses objets
    /// (« Reverted the Divine Light curve window… », 10.1.2a ; « The Nurse can no longer be Lightburned… », 6.7.0) : chemin
    /// [killer], ou [killer, élément] si un seul autre élément est cité, règle <c>mention_single</c>. Plusieurs killers
    /// cités (8.6.0 « Terror Radius ») laissent le chemin vide. L'ouverture du bloc (<see cref="Opening"/>) doit citer l'un
    /// d'eux : un réglage général qui nomme un killer en passant (« There is a new settings option in DbD! … », 7.5.0) ou
    /// une refonte de statut qui ne le cite qu'en fin de liste (« Hemorrhage Rework », 5.7.0) ne le concerne pas. Une
    /// section de systèmes ou de maps (défi d'archive « As The Executioner… », « Doctor's Office » de Treatment Theatre),
    /// ou une ouverture qui parle d'un système global (« Bots now know to crouch… The Hag's Phantasm Traps », 6.6.0) non
    /// plus : le killer n'y est que le contexte.
    /// </summary>
    private List<ElementLink>? SingleCharacter(List<ElementLink> mentions, string opening)
    {
        var entries = mentions.Select(link => catalog.Find(link.ElementKey)).ToList();
        if (entries.Count == 0 || entries.Exists(entry => entry is null) || GlobalSystemLabel().IsMatch(opening)
            || !catalog.FindMentions(opening).Any(cited => entries.Exists(entry => entry!.Key == cited.Key)))
        {
            return null;
        }

        var owners = entries.Select(entry => entry!.Kind switch
        {
            ElementKind.Killer => entry.Key,
            // Un add-on d'objet de survivant (Fog Vial) n'a pas de killer.
            ElementKind.Power or ElementKind.Addon or ElementKind.Item when entry.OwnerKey is { } owner
                && catalog.Find(owner)?.Kind == ElementKind.Killer => owner,
            _ => null,
        }).Distinct().ToList();
        if (owners is not [{ } killer])
        {
            return null;
        }

        var parts = entries.Select(entry => entry!.Key).Where(key => key != killer).Distinct().ToList();
        return
        [
            new ElementLink(killer, MentionSingleRule),
            .. parts is [var part] ? [new ElementLink(part, MentionSingleRule)] : Array.Empty<ElementLink>(),
        ];
    }

    /// <summary>Première phrase du bloc, précédée de sa tête si la première ligne n'est qu'un titre court (« Castle Vista », 8.2.0).</summary>
    private static string Opening(List<LineDraft> lines)
    {
        var first = SentenceEnd().Split(lines[0].Text, 2)[0];
        return lines.Count > 1 && WordCount(lines[0].Text) <= MaxHeaderWords && first.Length == lines[0].Text.Length
            ? $"{first} {SentenceEnd().Split(lines[1].Text, 2)[0]}"
            : first;
    }

    private static List<LineDraft> Lines(NoteNode root, bool header)
    {
        var lines = new List<LineDraft>();
        Collect(root, 0, header, lines);
        return lines;
    }

    /// <remarks>« We've done the following fixes since PTB: » et sa liste (6.7.0) corrigent la PTB, pas le live.</remarks>
    private BlockRole RoleOf(NoteNode root, SectionScope scope, List<LineDraft> lines) =>
        !lines.Exists(line => line.Describes) ? BlockRole.Meta
        : root.Children.Count > 0 && scope.Role is null or BlockRole.Change && PtbFixIntro().IsMatch(root.Text) ? BlockRole.PtbFix
        : BaseRole(root, scope);

    private BlockRole BaseRole(NoteNode root, SectionScope scope) =>
        scope.Role ?? (scope.IsRoot && root.Kind == NodeKind.Paragraph && hasHeadings ? BlockRole.Meta : BlockRole.Change);

    /// <summary>
    /// Un paragraphe et la liste qui le suit forment un bloc s'il nomme un élément (« Autodidact: », 8.1.0), ou s'il
    /// l'introduit par « : » et que la liste n'énumère que des lignes sans nom (« … including: » puis « Bloodpoints »,
    /// 8.6.0). Sinon (note de développeur, liste d'éléments nommés), chaque entrée reste un bloc.
    /// </summary>
    private bool KeepsList(NoteNode paragraph, SectionScope scope)
    {
        var head = HeadOf(paragraph, scope);
        if (head.Name is not null && Resolve(head, scope, BaseRole(paragraph, scope)) is not null)
        {
            return true;
        }

        return paragraph.Text.EndsWith(':') && !paragraph.AllItalic && !DevNote().IsMatch(paragraph.Text)
            && paragraph.Children.TrueForAll(child => child.Children.Count == 0 && ElementCandidates.Of(child) is null);
    }

    /// <summary>
    /// Catégorie du bloc : celle de sa section, sauf quand ce qu'il touche la précise, jamais pour du nouveau contenu :
    /// killers cités seuls (<see cref="CitesKillersOnly"/>), ou changement et ajustement PTB dont le chemin finit sur un
    /// perk sous un titre fourre-tout ou de systèmes (« Gameplay Features » de 9.0.0 PTB ; « Monstrous Shrine », 6.1.0,
    /// et « Scourge Hook: Hangman's Trick », 7.1.0, que leur nom fait lire comme des systèmes).
    /// </summary>
    private Category CategoryOf(BlockRole role, Category category, IReadOnlyList<ElementLink> path, List<ElementLink> mentions) =>
        CitesKillersOnly(role, category, path, mentions) ? Category.Killers
        : role is BlockRole.Change or BlockRole.PtbDelta && category is Category.Other or Category.Systems
            && path.Count > 0 && catalog.Find(path[^1].ElementKey)?.Kind == ElementKind.Perk ? Category.Perks
        : category;

    /// <summary>
    /// Changement énoncé hors de la section de ses killers, sans titre thématique au-dessus (8.6.0 « Features > Terror
    /// Radius ») : les killers cités restent des mentions, mais le bloc prend leur catégorie.
    /// </summary>
    private bool CitesKillersOnly(BlockRole role, Category category, IReadOnlyList<ElementLink> path, List<ElementLink> mentions) =>
        role == BlockRole.Change && category == Category.Other
        && (path is [{ Rule: MentionSingleRule }, ..]
            || (path.Count == 0 && mentions.Count > 0 && mentions.TrueForAll(link => catalog.Find(link.ElementKey)?.Kind == ElementKind.Killer)));

    /// <summary>
    /// Renommages annoncés dans le bloc : celui de la tête désigne l'élément du bloc, ceux des sous-lignes (perks renommés
    /// de 7.4.0, « X is now Y » de 9.4.0) l'élément qui porte le nouveau nom. Un nouveau nom encore inconnu reste en
    /// attente : il peut n'être découvert que par une note postérieure (<see cref="ArchiveAnalyzer"/>). Un ancien nom en
    /// annotation (« Sharpened Mount (was Chain Mail Fragment): ») ne vaut que pour l'add-on de la tête, jamais en attente.
    /// </summary>
    private (List<ElementAliasSignal> Resolved, List<RenameSignal> Pending) Renames(List<LineDraft> lines, CatalogEntry? own, RenameSignal? head, SectionScope scope)
    {
        var owner = scope.OwnerKiller(catalog);
        var signals = new List<ElementAliasSignal>();
        var pending = new List<RenameSignal>();
        if (head is not null && own is not null && (!head.Annotation || own.Kind == ElementKind.Addon))
        {
            signals.Add(new ElementAliasSignal(own.Key, head.OldName));
        }
        else if (head is { Annotation: false })
        {
            pending.Add(head);
        }

        foreach (var signal in lines.Skip(1).Select(line => ElementCandidates.Rename(line.Text)).OfType<RenameSignal>())
        {
            if (ResolveRename(catalog, signal, owner) is { } resolved)
            {
                signals.Add(resolved);
            }
            else
            {
                pending.Add(signal);
            }
        }

        return (signals, pending);
    }

    /// <summary>Alias que donne un renommage : l'ancien nom, sur l'élément qui porte le nouveau.</summary>
    internal static ElementAliasSignal? ResolveRename(ElementCatalog catalog, RenameSignal signal, string? owner = null) =>
        catalog.Resolve(signal.NewName, null, owner) is { Kind: not ElementKind.Chapter } entry ? new ElementAliasSignal(entry.Key, signal.OldName) : null;

    private static void Collect(NoteNode node, int depth, bool header, List<LineDraft> lines)
    {
        lines.Add(Line(node, depth, (header && depth == 0) || node.Kind == NodeKind.Pseudo));
        foreach (var child in node.Children.Where(child => child.Kind != NodeKind.Image))
        {
            Collect(child, depth + 1, header, lines);
        }
    }

    private static LineDraft Line(NoteNode node, int depth, bool heading) =>
        new(node.Text, depth, heading, IsDevNote(node), DeltaMarkers.IsDelta(node.Text), DeltaMarkers.PreviousValue(node.Text));

    /// <summary>Note de développeur ; un paragraphe en italique qui garde sa liste est un nom (« Compound Thirty-Three », 8.0.0).</summary>
    private static bool IsDevNote(NoteNode node) =>
        DevNote().IsMatch(node.Text) || (node.Kind == NodeKind.Paragraph && node.AllItalic && node.Children.Count == 0);

    /// <summary>Nom en gras suivi d'une liste, sans libellé de section : un élément et sa description, pas un titre.</summary>
    private bool IsElementGroup(NoteNode pseudo)
    {
        if (pseudo.Children.Count == 0 || GroupName(pseudo) is not { } name)
        {
            return false;
        }

        if (catalog.Resolve(name) is { } entry && GroupKinds.Contains(entry.Kind))
        {
            return true;
        }

        return SectionRules.Match(pseudo.Text) is null;
    }

    /// <summary>Paragraphe suivi de sa liste qui nomme un élément connu : le groupe d'un autre élément.</summary>
    private bool NamesNextGroup(NoteNode node, SectionScope scope) =>
        node is { Kind: NodeKind.Paragraph, Children.Count: > 0 }
        && (ElementCandidates.Of(node) ?? ElementCandidates.Bare(node)) is { } name
        && catalog.Resolve(name, scope.DiscoveryKind, scope.OwnerKiller(catalog)) is not null;

    /// <summary>
    /// Paragraphe à libellé gras (« [b]X[/b] - … », « [b]X:[/b] … ») qui ne nomme aucun élément connu : un autre sujet
    /// (« [b]Stranger Things Perks[/b] - now that the Stranger Things DLC… » sous « [b]Made For This[/b] », 7.4.0), qui
    /// ferme le groupe au lieu d'en hériter. Une note de développeur reste sous son changement.
    /// </summary>
    private bool OpensOtherSubject(NoteNode node, SectionScope scope)
    {
        if (node is not { Kind: NodeKind.Paragraph, AllBold: false } || node.BoldPrefix.Length == 0
            || node.BoldPrefix.Length > node.Text.Length || IsDevNote(node))
        {
            return false;
        }

        var rest = node.Text[node.BoldPrefix.Length..].TrimStart();
        var labelled = node.BoldPrefix.EndsWith(':') || rest.StartsWith(':') || rest.StartsWith('-') || rest.StartsWith('–');
        return labelled
            && (ElementCandidates.Of(node) is not { } name || catalog.Resolve(name, scope.DiscoveryKind, scope.OwnerKiller(catalog)) is null);
    }

    /// <summary>
    /// Libellé de section en gras pris pour un paragraphe (« [b]Misc.[/b] » après « [b]Filthy Slippers (was Iridescent
    /// Brick)[/b] », 7.5.0) : il ferme le groupe de l'élément qui le précède.
    /// </summary>
    private static bool IsLabelParagraph(NoteNode node) =>
        node is { Kind: NodeKind.Paragraph, AllBold: true } && SectionRules.Match(node.Text) is not null;

    private static string? GroupName(NoteNode pseudo) => ElementCandidates.Normalize(pseudo.Text.TrimEnd(':', ' ').Trim());

    private void Classify(BlockDraft block, SectionScope scope, bool rootNamesElement)
    {
        var describing = block.Lines.Where(line => line.Describes).ToList();
        block.Deferred = block.Lines.Exists(line => DeltaMarkers.IsDeferred(line.Text));

        switch (block.Role)
        {
            case BlockRole.Bugfix:
                Decide(block, [new NatureVerdict(Nature.Fix, "section_bugfix")]);
                break;
            case BlockRole.PtbFix:
                Decide(block, [new NatureVerdict(Nature.Fix, "section_ptb_fix")]);
                break;
            case BlockRole.Change:
                var context = new NatureContext(scope.MatchedLabels, block.Category, false);
                Decide(block, [.. block.Lines
                    .Where(line => !line.DevNote)
                    .Select(line => NatureRules.ForChangeLine(
                        line.Text,
                        context with { InElementBlock = scope.KillerScope || (rootNamesElement && line.Depth > 0) }))]);
                block.NatureSuggestion = Agree(describing.Select(line => NatureRules.SuggestPolarity(line.Text)));
                break;
            default:
                Decide(block, [new NatureVerdict(Nature.Unclassified, "not_a_change")]);
                break;
        }

        if (block.Role == BlockRole.Change && block.Own is { } own && StatefulKinds.Contains(own.Kind))
        {
            var announced = block.HasRule(NatureRules.SectionNew) || block.Natures.Contains(Nature.Rework);
            var prior = liveStateLengths.TryGetValue(own.Key, out var length) ? length : (int?)null;
            block.State = FullTextRules.StateOf(block.Lines, announced, prior, (name, sameKind) => NamesOtherElement(name, own, sameKind));
        }
    }

    /// <summary>Le nom désigne un élément à état autre que <paramref name="own"/>, du même type si <paramref name="sameKind"/> : le bloc décrit plusieurs éléments.</summary>
    private bool NamesOtherElement(string name, CatalogEntry own, bool sameKind) =>
        ElementCandidates.Normalize(name) is { } normalized
        && catalog.Resolve(normalized) is { } entry
        && entry.Key != own.Key
        && (sameKind ? entry.Kind == own.Kind : StatefulKinds.Contains(entry.Kind));

    /// <summary>Natures du bloc : union ordonnée ; « non classée » s'efface dès qu'une règle a tranché une ligne.</summary>
    private static void Decide(BlockDraft block, IReadOnlyList<NatureVerdict> verdicts)
    {
        var decisive = verdicts.Where(verdict => verdict.Nature != Nature.Unclassified).ToList();
        IReadOnlyList<NatureVerdict> kept = decisive.Count > 0 ? decisive
            : verdicts.Count > 0 ? verdicts
            : [new NatureVerdict(Nature.Unclassified, NatureRules.Default)];
        block.Natures = [.. kept.Select(verdict => verdict.Nature).Distinct()];
        block.NatureRules = [.. kept.Select(verdict => verdict.Rule).Distinct(StringComparer.Ordinal)];
    }

    private static Nature? Agree(IEnumerable<Nature?> suggestions)
    {
        var distinct = suggestions.OfType<Nature>().Distinct().Take(2).ToList();
        return distinct.Count == 1 ? distinct[0] : null;
    }

    private List<ElementLink> Mentions(List<LineDraft> lines, IReadOnlyList<ElementLink> path)
    {
        var excluded = path.Select(link => link.ElementKey).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. lines
                .SelectMany(line => catalog.FindMentions(line.Text))
                .Where(entry => excluded.Add(entry.Key))
                .Select(entry => new ElementLink(entry.Key, entry.Origin == ElementOrigin.Discovered ? "mention_discovered" : "mention")),
        ];
    }

    private ElementLink? ResolveSectionElement(string label, SectionScope scope, BlockRole role)
    {
        var trimmed = label.Trim().TrimEnd(':').Trim();
        if (NewElementLabel().Match(trimmed) is { Success: true } announced)
        {
            var kind = announced.Groups["item"].Success ? ElementKind.Item : KindOfAnnouncement(announced.Groups["kind"].Value);
            var name = Parenthetical().Replace(announced.Groups["name"].Value, string.Empty).Trim();
            var entry = catalog.Resolve(name, kind)
                ?? (kind is ElementKind.Killer or ElementKind.Survivor ? catalog.ResolveByFirstName(name, kind) : null)
                ?? (kind is ElementKind.Map or ElementKind.Realm ? NamedPlace(name) : null)
                ?? (role == BlockRole.Change && CanDiscover(name) ? catalog.Discover(DisplayName(name), kind, RoleOf(kind, scope), null) : null);
            return entry is null ? null : new ElementLink(entry.Key, SectionNewRule);
        }

        if (PowerLabel().IsMatch(trimmed))
        {
            var killer = scope.OwnerKiller(catalog);
            return killer is not null && catalog.Find(ElementKey.Of(ElementKind.Power, ElementKey.SlugOf(killer))) is { } power
                ? new ElementLink(power.Key, "section_power")
                : null;
        }

        return NamedInLabel(trimmed) is { } named ? new ElementLink(named.Key, "section") : null;
    }

    /// <summary>Élément que nomme un libellé de titre (« Killer Update - The Trickster », « The Clown's Add-Ons »), sans découverte.</summary>
    private CatalogEntry? NamedInLabel(string trimmed)
    {
        if (MechanicLabel().IsMatch(trimmed))
        {
            return null;
        }

        var stripped = SectionDecoration().Replace(SectionPrefix().Replace(trimmed, string.Empty), string.Empty).Trim();
        return (stripped.Length > 0 ? catalog.Resolve(stripped) : null)
            ?? catalog.FindInLabel(trimmed).FirstOrDefault(entry => entry.Kind != ElementKind.Chapter)
            ?? catalog.FindKillerByShortName(trimmed);
    }

    /// <summary>
    /// Map ou royaume qu'une annonce nomme avec son royaume (« New Map: Dvarka Deepwood - Toba Landing », 7.0.0) : la
    /// seule partie que le référentiel reconnaît comme map ou royaume.
    /// </summary>
    private CatalogEntry? NamedPlace(string name)
    {
        var places = NameSeparator().Split(name)
            .Select(part => catalog.Resolve(part, ElementKind.Map))
            .Where(entry => entry is { Kind: ElementKind.Map or ElementKind.Realm })
            .Distinct()
            .Take(2)
            .ToList();
        return places is [var place] ? place : null;
    }

    /// <param name="strict">
    /// Tête nue : seul un élément du référentiel, ou un élément découvert du type attendu par la section ou propre au killer
    /// de la section (« The Artist > Ink Egg », 7.0.0), la reconnaît ; un nom découvert ailleurs ne suffit pas. Elle ne découvre que les types absents du référentiel (add-ons, objets,
    /// offrandes) : sous un titre de perks, « Characters' Bio Pages » (8.4.0) n'est pas un perk.
    /// </param>
    /// <param name="hint">Type désigné par la forme de la tête quand la section n'en attend aucun (<see cref="AddonHint"/>).</param>
    private CatalogEntry? ResolveOwn(string name, SectionScope scope, BlockRole role, bool strict, ElementKind? hint = null)
    {
        var owner = scope.OwnerKiller(catalog);
        var expected = scope.DiscoveryKind ?? hint;
        var known = catalog.Resolve(name, expected, owner);
        if (strict && known is not null && known.Origin != ElementOrigin.Catalog && known.Kind != expected
            && (owner is null || known.OwnerKey != owner))
        {
            known = null;
        }

        if (known is not null && role == BlockRole.Change)
        {
            var adoptive = DiscoveryOwner(ElementKind.Addon, scope, owner);
            known = Adopt(known, adoptive, RoleOf(ElementKind.Addon, scope, adoptive));
        }

        if (known is not null || role != BlockRole.Change || expected is not { } kind || !CanDiscover(name)
            || (strict && !UncatalogedKinds.Contains(kind)))
        {
            return known;
        }

        var discoveredOwner = DiscoveryOwner(kind, scope, owner);
        return catalog.Discover(DisplayName(name), kind, RoleOf(kind, scope, discoveredOwner), discoveredOwner);
    }

    /// <summary>
    /// Propriétaire d'un add-on ou d'un objet découvert : le killer de la section (« The Terrifier > Special Items: Toys »,
    /// « The Lich > Hand of Vecna »), sinon, pour un add-on, l'objet de survivant du chemin (« Fog Vial Add-ons »).
    /// </summary>
    private string? DiscoveryOwner(ElementKind kind, SectionScope scope, string? killer) =>
        kind switch
        {
            ElementKind.Item => killer,
            ElementKind.Addon => killer ?? scope.ElementPath
                .Select(link => catalog.Find(link.ElementKey))
                .LastOrDefault(entry => entry is { Kind: ElementKind.Item, Role: Role.Survivor })?.Key,
            _ => null,
        };

    /// <remarks>
    /// Un add-on prend le rôle de son propriétaire ; sans propriétaire, celui d'un titre d'objets de survivant (« Med-kit
    /// Addons », « MAP ITEM ADD-ONS ») ou d'un libellé de rôle. Sans aucun de ces indices, il reste sans rôle.
    /// </remarks>
    private Role? RoleOf(ElementKind kind, SectionScope scope, string? owner = null) =>
        kind switch
        {
            ElementKind.Killer => Role.Killer,
            ElementKind.Survivor => Role.Survivor,
            ElementKind.Item => owner is not null ? Role.Killer : Role.Survivor,
            ElementKind.Addon => owner is not null ? catalog.Find(owner)?.Role ?? Role.Killer
                : scope.SurvivorItems ? Role.Survivor
                : scope.DiscoveryRole,
            ElementKind.Perk => scope.DiscoveryRole ?? scope.ElementPath.Select(link => catalog.Find(link.ElementKey)?.Role).LastOrDefault(found => found is not null),
            _ => null,
        };

    /// <summary>
    /// Nom découvrable qui n'en joint pas deux : « Surge and Scourge Hook: Pain Resonance » (7.5.0) cite deux perks et n'en
    /// nomme pas un troisième ; « Barbecue and Chili » reste un nom, aucune de ses moitiés n'étant un élément.
    /// </summary>
    /// <param name="ownerNamed">Nom suivi de son propriétaire (« Blind Warrior - White (Wraith) ») : le tiret reste dans le nom.</param>
    private bool CanDiscover(string name, bool ownerNamed = false) =>
        IsDiscoverable(name, ownerNamed)
        && !(Conjunction().Match(name) is { Success: true } joined
            && new[] { joined.Groups["left"].Value, joined.Groups["right"].Value }
                .Any(part => PerkFamilyOnly().IsMatch(part) || catalog.Resolve(part) is not null));

    /// <summary>Garde-fou de découverte : un nom propre court, en majuscules initiales, sans ponctuation de phrase.</summary>
    private static bool IsDiscoverable(string name, bool ownerNamed)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length is 0 or > MaxDiscoveredWords || name.Length > MaxDiscoveredLength || ForbiddenInName().IsMatch(name))
        {
            return false;
        }

        if (PerkFamilyOnly().IsMatch(name) || (name.Contains(':', StringComparison.Ordinal) && !PerkFamily().IsMatch(name)))
        {
            return false;
        }

        // « "Discipline" - Class III » : le tiret entre une famille entre guillemets, ou un nom suivi de son propriétaire, et
        // la variante n'est pas un mot ; ailleurs (« Dvarka Deepwood - Toba Landing »), il joint deux noms.
        var dashInName = ownerNamed || name.StartsWith('"');
        return words.All(word =>
        {
            var letters = word.TrimStart('"', '\'', '(');
            return letters.Length == 0 || (dashInName && letters is "-" or "–") || MinorWords.Contains(letters.ToLowerInvariant())
                || char.IsUpper(letters[0]) || char.IsDigit(letters[0]);
        }) && char.IsLetter(name.TrimStart('"', '\'')[0]);
    }

    /// <summary>
    /// Nom enregistré d'un élément découvert : tout en capitales (titres 2016-2019, « NEW SURVIVOR: SHANE WIIGWAAS ») remis
    /// en casse de titre, guillemets d'une partie du nom retirés (« "Bad Man's" Last Breath »), sauf ceux d'une famille
    /// suivie d'un tiret (« "Order" - Class I », add-ons de The Doctor), que la note écrit toujours ainsi. Les guillemets
    /// ne comptent ni dans la clé ni dans la comparaison des noms : la note qui les écrit retrouve l'élément.
    /// </summary>
    private static string DisplayName(string name)
    {
        var unquoted = QuotedPart().Replace(name, "${part}");
        return unquoted.Any(char.IsLower) ? unquoted : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(unquoted.ToLowerInvariant());
    }

    private static ElementKind KindOfAnnouncement(string word) =>
        word.ToLowerInvariant() switch
        {
            "killer" => ElementKind.Killer,
            "survivor" => ElementKind.Survivor,
            "perk" => ElementKind.Perk,
            "map" => ElementKind.Map,
            "realm" => ElementKind.Realm,
            "offering" => ElementKind.Offering,
            _ => ElementKind.Item,
        };

    private static ElementKind? DiscoveryKindOf(string normalizedLabel) =>
        AddonLabel().IsMatch(normalizedLabel) ? ElementKind.Addon
        : PerkLabel().IsMatch(normalizedLabel) ? ElementKind.Perk
        : OfferingLabel().IsMatch(normalizedLabel) ? ElementKind.Offering
        : ItemLabel().IsMatch(normalizedLabel) ? ElementKind.Item
        : null;

    private static int WordCount(string text) => text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

    /// <param name="Name">Nom candidat, avant résolution.</param>
    /// <param name="Bare">Tête nue : nom seulement si le référentiel le reconnaît.</param>
    /// <param name="Rename">Renommage annoncé par la tête : le nouveau nom désigne l'élément.</param>
    /// <param name="Kind">Type désigné par la forme de la tête, à défaut d'un type attendu par la section.</param>
    /// <param name="Rule">Règle du lien vers l'élément de la tête, à la place de <c>heading</c> / <c>prefix</c>.</param>
    /// <param name="Owner">Killer que la tête donne pour propriétaire à son add-on (<see cref="SuffixOwner"/>).</param>
    private sealed record Head(string? Name, bool Bare, RenameSignal? Rename, ElementKind? Kind = null, string? Rule = null, string? Owner = null);

    [GeneratedRegex(@"""(?<part>[^""]+)""(?!\s*[-–])", RegexOptions.CultureInvariant)]
    private static partial Regex QuotedPart();

    [GeneratedRegex(@"^(dev(eloper)?'?s? note|design note|note from the dev|note\s*:)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DevNote();

    [GeneratedRegex(@"^new (killer|survivor)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NewCharacterLabel();

    [GeneratedRegex(@"^new (?<kind>killer|survivor|perk|map|realm|item|offering)(?<item> item)?\s*[-–:]\s*(?<name>.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NewElementLabel();

    [GeneratedRegex(@"\s*\([^)]*\)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex Parenthetical();

    [GeneratedRegex(@"^(?:(?:the )?killer )?power\b|^special (?:ability|attack|power)\b|^killer power\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PowerLabel();

    [GeneratedRegex(@"^special (?:effect|item|action)s?\b|^innate skills?\b|^basekit\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MechanicLabel();

    [GeneratedRegex(@"\bbots?\b|matchmaking|bloodweb|bloodpoints|\barchives?\b|\btome|\brift|progression|cross-?play|anti-?cheat|dedicated servers|shrine", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GlobalSystemLabel();

    [GeneratedRegex(@"['’]s$", RegexOptions.CultureInvariant)]
    private static partial Regex Possessive();

    [GeneratedRegex(@"^add-?ons?\s*:?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AddonsOnlyLabel();

    [GeneratedRegex(@"\bfix(?:es|ed)\b.*\b(?:since|from) (?:the )?ptb\s*:$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PtbFixIntro();

    [GeneratedRegex(@"^special items?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SpecialItemsLabel();

    [GeneratedRegex(@"\bsurvivor items?\b|\b(?:toolbox|med-?kit|flashlight|fog vial|key|map)(?:es|s)?(?: item)? add-?ons?\b", RegexOptions.CultureInvariant)]
    private static partial Regex SurvivorItemsLabel();

    [GeneratedRegex(@"^(?:(?:killer|survivor|map) (?:rework|adjustments?|updates?|changes)|updated (?:killer|survivor|map))\s*[-–:]\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SectionPrefix();

    [GeneratedRegex(@"(?:['’]s)?\s*(?:[-–]\s*)?(?:changes|updates?|power|add-?ons?|basekit|balance\b.*|rework|adjustments?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SectionDecoration();

    [GeneratedRegex(@"^the [a-z]", RegexOptions.CultureInvariant)]
    private static partial Regex TheSomething();

    [GeneratedRegex(@"\bkillers?\b", RegexOptions.CultureInvariant)]
    private static partial Regex KillerLabel();

    [GeneratedRegex(@"\bsurvivors?\b", RegexOptions.CultureInvariant)]
    private static partial Regex SurvivorLabel();

    [GeneratedRegex(@"add-?ons?\b", RegexOptions.CultureInvariant)]
    private static partial Regex AddonLabel();

    [GeneratedRegex(@"\bperks?\b", RegexOptions.CultureInvariant)]
    private static partial Regex PerkLabel();

    [GeneratedRegex(@"\bofferings?\b", RegexOptions.CultureInvariant)]
    private static partial Regex OfferingLabel();

    [GeneratedRegex(@"\bitems?\b", RegexOptions.CultureInvariant)]
    private static partial Regex ItemLabel();

    [GeneratedRegex(@"[%()\[\]{}<>=+/\\!?;,]|\d+(?:\.\d+)?\s*(?:%|s\b|m\b)", RegexOptions.CultureInvariant)]
    private static partial Regex ForbiddenInName();

    [GeneratedRegex(@"^(?:Hex|Boon|Scourge Hook|Invocation|Teamwork)\s*:", RegexOptions.CultureInvariant)]
    private static partial Regex PerkFamily();

    [GeneratedRegex(@"^(?<left>.+?)\s+(?:and|&)\s+(?<right>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex Conjunction();

    [GeneratedRegex(@"^(?:Hex|Boon|Scourge Hook|Invocation|Teamwork)\s*:?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PerkFamilyOnly();

    [GeneratedRegex(@"(?<=[.!?])\s+", RegexOptions.CultureInvariant)]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\b(?:form|mode|state|stance)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PowerState();

    // Libellé « Nom: » en tête de ligne, famille de perk comprise (« Hex: Ruin: »).
    [GeneratedRegex(@"^(?<name>(?:(?:Hex|Boon|Scourge Hook|Invocation|Teamwork)\s*:\s*)?[A-Z][^:]{1,40}?)\s*:\s+(?=\S)", RegexOptions.CultureInvariant)]
    private static partial Regex ColonLabel();

    // « Dvarka Deepwood - Toba Landing » : royaume et map d'une annonce de map.
    [GeneratedRegex(@"\s+[-–]\s+", RegexOptions.CultureInvariant)]
    private static partial Regex NameSeparator();
}
