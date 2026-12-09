using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Entities;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Tests.Integration.Read;

/// <summary>
/// Jeu de données des tests de lecture, inséré tel que l'ingestion l'écrirait :
/// <list type="bullet">
/// <item>6.0.1 (plancher, 2022-06-16) ;</item>
/// <item>10.1.0 mid-chapter (2026-09-02) : Sprint Burst, premier texte complet ; Quick Gambit, ajustement ;</item>
/// <item>10.2.0 PTB (2026-09-22) : Sprint Burst en PTB, texte complet ;</item>
/// <item>10.2.0 chapitre 46 « Ashen Requiem » (2026-10-06) : nouveau tueur The Executioner et son perk
/// Final Verdict, Sprint Burst (deuxième texte), changement sans élément, delta PTB, correctifs, problème
/// connu ; annonce PTB-to-Live rattachée (exclue du récap) ;</item>
/// <item>10.2.1 bugfix (2026-10-20) : Sprint Burst (troisième texte), Final Verdict republié sous « New
/// Killer Perks » (pas nouveau une seconde fois), correctifs ;</item>
/// <item>10.2.2 hotfix (2026-11-03) : Quick Gambit, ancien nom Bitter Gambit (renommé en 10.2.1).</item>
/// </list>
/// </summary>
internal sealed class RecapDataset
{
    public const string FloorDate = "2022-06-16";
    public const string MidChapterDate = "2026-09-02";
    public const string PtbDate = "2026-09-22";
    public const string ChapterDate = "2026-10-06";
    public const string BugfixDate = "2026-10-20";
    public const string HotfixDate = "2026-11-03";

    public const string SprintBurstFrench = "Course effrénée";

    public const string SprintBurstFirst = "Sprint Burst\nWhen starting to run, break into a sprint at 150% of your normal running speed for 3 seconds.\nCauses the Exhausted status effect for 60 seconds.";
    public const string SprintBurstPtb = "Sprint Burst\nWhen starting to run, break into a sprint at 150% of your normal running speed for 3 seconds.\nCauses the Exhausted status effect for 30 seconds.";
    public const string SprintBurstSecond = "Sprint Burst\nWhen starting to run, break into a sprint at 150% of your normal running speed for 3 seconds.\nCauses the Exhausted status effect for 50 seconds.";
    public const string SprintBurstThird = "Sprint Burst\nWhen starting to run, break into a sprint at 150% of your normal running speed for 2 seconds.\nCauses the Exhausted status effect for 50 seconds.";

    public const string GeneratorLine = "Generators now regress 10% faster when kicked by the Killer.";

    public const string MentionOnlyLine = "Reverted the Final Verdict aura window to 4 seconds (was 5 seconds).";

    public const string ExampleCitationLine = "New aura types are available for color customization (e.g. Sprint Burst).";

    /// <summary>Règle de nature d'un ajout placé sous un titre « New … » (parseur-steam.md §7.2).</summary>
    private const string SectionNew = IntroductionRule.SectionNewRule;

    /// <summary>Règle d'un ajout décidé sur le verbe de la ligne (« Added … »), hors titre « New … ».</summary>
    private const string AddedVerb = "added";

    private readonly RecapDbContext _database;
    private long _nextGid = 5_000_000_000_000_000_000;
    private int _nextHash;

    private RecapDataset(RecapDbContext database)
    {
        _database = database;
    }

    public Element MegThomas { get; private set; } = null!;

    public Element SprintBurst { get; private set; } = null!;

    public Element QuickGambit { get; private set; } = null!;

    public Element Executioner { get; private set; } = null!;

    public Element FinalVerdict { get; private set; } = null!;

    public Element ChapterElement { get; private set; } = null!;

    public Element GambitCharm { get; private set; } = null!;

    public Patch Chapter { get; private set; } = null!;

    public static async Task<RecapDataset> SeedAsync(RecapDbContext database)
    {
        var dataset = new RecapDataset(database);
        await dataset.SeedCoreAsync();
        return dataset;
    }

    /// <summary>
    /// Complément du jeu de base, pour 10.2.1 : un objet de The Executioner (comme les jouets de The
    /// Terrifier) changé, et un correctif dont le chemin et les mentions citent Final Verdict et son
    /// propriétaire.
    /// </summary>
    public static async Task SeedKillerItemAsync(RecapDbContext database)
    {
        var dataset = new RecapDataset(database);
        var patch = await database.Patches.SingleAsync(patch => patch.Slug == "10.2.1");
        var note = await database.PatchNotes.Where(link => link.PatchId == patch.Id && link.Kind == NoteKind.Main).Select(link => link.SourceNote!).SingleAsync();
        var executioner = await database.Elements.SingleAsync(element => element.Key == "killer:the-executioner");
        var verdict = await database.Elements.SingleAsync(element => element.Key == "perk:final-verdict");
        var toy = dataset.AddElement(ElementKind.Item, "verdict-scroll", "Verdict Scroll", null, executioner);
        dataset.AddBlock(patch, note, null, 90, BlockRole.Change, Category.Killers, [Nature.Unclassified], ["Verdict Scroll", "Duration increased to 10 seconds (was 8 seconds)."], path: [executioner, toy]);
        dataset.AddBlock(
            patch,
            note,
            null,
            91,
            BlockRole.Bugfix,
            Category.Other,
            [Nature.Fix],
            ["Fixed an issue where The Executioner's Final Verdict revealed hooked Survivors."],
            path: [executioner, verdict],
            mentions: [verdict],
            topic: Category.Killers);
        await database.SaveChangesAsync();
    }

    /// <summary>
    /// Complément du jeu de base, pour 10.2.1 : un changement de pouvoir sans chemin, qui ne cite Final Verdict
    /// qu'en mention (cas réel du hotfix 10.1.2a pour The Judgment).
    /// </summary>
    public static async Task SeedMentionOnlyChangeAsync(RecapDbContext database)
    {
        var dataset = new RecapDataset(database);
        var patch = await database.Patches.SingleAsync(patch => patch.Slug == "10.2.1");
        var note = await database.PatchNotes.Where(link => link.PatchId == patch.Id && link.Kind == NoteKind.Main).Select(link => link.SourceNote!).SingleAsync();
        var verdict = await database.Elements.SingleAsync(element => element.Key == "perk:final-verdict");
        dataset.AddBlock(patch, note, null, 92, BlockRole.Change, Category.Other, [Nature.Unclassified], [MentionOnlyLine], mentions: [verdict]);
        await database.SaveChangesAsync();
    }

    /// <summary>
    /// Complément du jeu de base, pour la PTB 10.2.0 : The Executioner et Final Verdict y sont ajoutés avant
    /// leur sortie live (cas réel de The Lich en 8.0.0 PTB), et Quick Gambit, déjà rattaché en live par
    /// 10.1.0, y figure dans un bloc d'ajout.
    /// </summary>
    public static async Task SeedPtbIntroductionAsync(RecapDbContext database)
    {
        var dataset = new RecapDataset(database);
        var patch = await database.Patches.SingleAsync(patch => patch.Slug == "10.2.0-ptb");
        var note = await database.PatchNotes.Where(link => link.PatchId == patch.Id && link.Kind == NoteKind.Main).Select(link => link.SourceNote!).SingleAsync();
        var executioner = await database.Elements.SingleAsync(element => element.Key == "killer:the-executioner");
        var verdict = await database.Elements.SingleAsync(element => element.Key == "perk:final-verdict");
        var gambit = await database.Elements.SingleAsync(element => element.Key == "perk:quick-gambit");
        dataset.AddBlock(patch, note, null, 2, BlockRole.Change, Category.NewContent, [Nature.Addition], ["Final Verdict", "After hooking a Survivor, see the auras of all other Survivors for 3 seconds."], path: [executioner, verdict], natureRule: SectionNew);
        dataset.AddBlock(patch, note, null, 3, BlockRole.Change, Category.NewContent, [Nature.Addition], ["Quick Gambit", "Now also works in the Basement."], path: [gambit], natureRule: SectionNew);
        await database.SaveChangesAsync();
    }

    /// <summary>
    /// Complément du jeu de base : une map que 10.2.0 ne rattache par son chemin que dans un delta PTB
    /// (cas réel de Toba Landing en 7.0.0).
    /// </summary>
    public static async Task SeedPtbDeltaOnlyElementAsync(RecapDbContext database)
    {
        var dataset = new RecapDataset(database);
        var patch = await database.Patches.SingleAsync(patch => patch.Slug == "10.2.0");
        var note = await database.PatchNotes.Where(link => link.PatchId == patch.Id && link.Kind == NoteKind.Main).Select(link => link.SourceNote!).SingleAsync();
        var landing = dataset.AddElement(ElementKind.Map, "toba-landing", "Toba Landing", null);
        dataset.AddBlock(patch, note, null, 50, BlockRole.PtbDelta, Category.Maps, [Nature.Unclassified], ["Reduced the amount of vegetation."], path: [landing]);
        await database.SaveChangesAsync();
    }

    /// <summary>
    /// Complément du jeu de base : ajouts décidés sur le verbe de la ligne, hors titre « New … », au premier
    /// rattachement d'éléments plus anciens que l'archive (cas réels de l'archive rejouée).
    /// <list type="bullet">
    /// <item>10.1.0 : « Added new chase music to The Ghost Face. » sous « Features » (The Ghost Face en 5.7.2,
    /// The Blight en 4.7.1) ;</item>
    /// <item>10.2.0 PTB et live : retouche visuelle « Added blood to Prestige hair. » sous « Visual Update: Haddie
    /// Kaur » (Haddie Kaur en 6.6.0) ;</item>
    /// <item>10.2.0 live : « Added: When you're the last Survivor alive… » sous « Survivor Perks › Sole
    /// Survivor » (Down to the Last en 6.1.0).</item>
    /// </list>
    /// </summary>
    public static async Task SeedLateAdditionsAsync(RecapDbContext database)
    {
        var dataset = new RecapDataset(database);
        var midChapter = await database.Patches.SingleAsync(patch => patch.Slug == "10.1.0");
        var ptb = await database.Patches.SingleAsync(patch => patch.Slug == "10.2.0-ptb");
        var chapter = await database.Patches.SingleAsync(patch => patch.Slug == "10.2.0");
        var ghostFace = dataset.AddElement(ElementKind.Killer, "the-ghost-face", "The Ghost Face", Role.Killer);
        var haddie = dataset.AddElement(ElementKind.Survivor, "haddie-kaur", "Haddie Kaur", Role.Survivor);
        var laurie = dataset.AddElement(ElementKind.Survivor, "laurie-strode", "Laurie Strode", Role.Survivor);
        var downToTheLast = dataset.AddElement(ElementKind.Perk, "down-to-the-last", "Down to the Last", null, laurie);

        var midNote = await MainNoteAsync(database, midChapter);
        var features = dataset.AddSection(midChapter, midNote, 10, ["Features"], BlockRole.Change, Category.Other);
        dataset.AddBlock(midChapter, midNote, features, 10, BlockRole.Change, Category.Killers, [Nature.Addition], ["Added new chase music to The Ghost Face."], path: [ghostFace], natureRule: AddedVerb);

        foreach (var patch in new[] { ptb, chapter })
        {
            var note = await MainNoteAsync(database, patch);
            var visual = dataset.AddSection(patch, note, 20, ["Content", "Visual Update: Haddie Kaur"], BlockRole.Change, Category.Ui);
            dataset.AddBlock(patch, note, visual, 20, BlockRole.Change, Category.Ui, [Nature.Addition], ["Added blood to Prestige hair."], path: [haddie], natureRule: AddedVerb);
        }

        var chapterNote = await MainNoteAsync(database, chapter);
        var soleSurvivor = dataset.AddSection(chapter, chapterNote, 21, ["Content", "Survivor Perks", "Sole Survivor"], BlockRole.Change, Category.Survivors);
        dataset.AddBlock(chapter, chapterNote, soleSurvivor, 21, BlockRole.Change, Category.Survivors, [Nature.Addition], ["Added: When you're the last Survivor alive, see the Killer's aura."], path: [downToTheLast], natureRule: AddedVerb);
        await database.SaveChangesAsync();
    }

    /// <summary>
    /// Complément du jeu de base, pour 10.2.2 : un changement d'interface sans élément qui ne cite Sprint Burst
    /// qu'en exemple (cas réel de « Auras Customization » en 10.0.0, « e.g. Corrupt Intervention »).
    /// </summary>
    public static async Task SeedExampleCitationAsync(RecapDbContext database)
    {
        var dataset = new RecapDataset(database);
        var patch = await database.Patches.SingleAsync(patch => patch.Slug == "10.2.2");
        var note = await MainNoteAsync(database, patch);
        var sprintBurst = await database.Elements.SingleAsync(element => element.Key == "perk:sprint-burst");
        var auras = dataset.AddSection(patch, note, 30, ["Features", "Auras Customization"], BlockRole.Change, Category.Ui);
        dataset.AddBlock(patch, note, auras, 30, BlockRole.Change, Category.Ui, [Nature.Unclassified], [ExampleCitationLine], mentions: [sprintBurst]);
        await database.SaveChangesAsync();
    }

    private static Task<SourceNote> MainNoteAsync(RecapDbContext database, Patch patch) =>
        database.PatchNotes.Where(link => link.PatchId == patch.Id && link.Kind == NoteKind.Main).Select(link => link.SourceNote!).SingleAsync();

    private async Task SeedCoreAsync()
    {
        AddElements();

        var floor = AddPatch("6.0.1", Channel.Live, PatchType.Bugfix, null, FloorDate);
        var floorNote = AddNote(floor, NoteKind.Main, "6.0.1 | Bugfix Patch", FloorDate);
        var floorSection = AddSection(floor, floorNote, 1, ["Bug Fixes"], BlockRole.Bugfix, Category.Other);
        AddBlock(floor, floorNote, floorSection, 1, BlockRole.Bugfix, Category.Other, [Nature.Fix], ["Fixed an issue where the lobby could not be joined."]);

        var midChapter = AddPatch("10.1.0", Channel.Live, PatchType.MidChapter, null, MidChapterDate);
        var midNote = AddNote(midChapter, NoteKind.Main, "10.1.0 | Mid-Chapter Patch Notes", MidChapterDate);
        var midPerks = AddSection(midChapter, midNote, 1, ["Perks", "Survivor Perk Updates"], BlockRole.Change, Category.Perks);
        var first = AddBlock(midChapter, midNote, midPerks, 1, BlockRole.Change, Category.Perks, [Nature.Rework], SprintBurstFirst.Split('\n'), path: [MegThomas, SprintBurst]);
        AddState(SprintBurst, midChapter, first, SprintBurstFirst);
        AddBlock(midChapter, midNote, midPerks, 2, BlockRole.Change, Category.Perks, [Nature.Unclassified], ["Bitter Gambit", "Cooldown reduced to 40 seconds (was 60 seconds)."], path: [QuickGambit]);

        var ptb = AddPatch("10.2.0", Channel.Ptb, PatchType.Ptb, "Ashen Requiem", PtbDate);
        var ptbNote = AddNote(ptb, NoteKind.Main, "10.2.0 | Public Test Build", PtbDate);
        var ptbPerks = AddSection(ptb, ptbNote, 1, ["Survivor Perk Updates"], BlockRole.Change, Category.Perks);
        var ptbBlock = AddBlock(ptb, ptbNote, ptbPerks, 1, BlockRole.Change, Category.Perks, [Nature.Unclassified], SprintBurstPtb.Split('\n'), path: [SprintBurst]);
        AddState(SprintBurst, ptb, ptbBlock, SprintBurstPtb);

        Chapter = AddPatch("10.2.0", Channel.Live, PatchType.Chapter, "Ashen Requiem", ChapterDate, chapterNumber: "46");
        var chapterNote = AddNote(Chapter, NoteKind.Main, "10.2.0 | Chapter 46: Ashen Requiem", ChapterDate);
        var newKiller = AddSection(Chapter, chapterNote, 1, ["Content", "New Killer: The Executioner"], BlockRole.Change, Category.NewContent);
        AddBlock(Chapter, chapterNote, newKiller, 1, BlockRole.Change, Category.Killers, [Nature.Addition], ["The Executioner", "A new Killer joins The Fog."], path: [Executioner], natureRule: SectionNew);
        var newPerks = AddSection(Chapter, chapterNote, 2, ["Content", "New Killer Perks"], BlockRole.Change, Category.NewContent);
        var verdict = AddBlock(Chapter, chapterNote, newPerks, 2, BlockRole.Change, Category.Perks, [Nature.Addition], ["Final Verdict", "After hooking a Survivor, see the auras of all other Survivors for 4 seconds."], path: [Executioner, FinalVerdict], natureRule: SectionNew);
        AddState(FinalVerdict, Chapter, verdict, "Final Verdict\nAfter hooking a Survivor, see the auras of all other Survivors for 4 seconds.");
        var chapterPerks = AddSection(Chapter, chapterNote, 3, ["Survivor Perk Updates"], BlockRole.Change, Category.Perks);
        var second = AddBlock(Chapter, chapterNote, chapterPerks, 3, BlockRole.Change, Category.Perks, [Nature.Unclassified], SprintBurstSecond.Split('\n'), path: [MegThomas, SprintBurst]);
        AddState(SprintBurst, Chapter, second, SprintBurstSecond);
        var gameplay = AddSection(Chapter, chapterNote, 4, ["Gameplay", "Killer Updates"], BlockRole.Change, Category.Systems);
        AddBlock(Chapter, chapterNote, gameplay, 4, BlockRole.Change, Category.Systems, [Nature.Unclassified], [GeneratorLine]);
        var fromPtb = AddSection(Chapter, chapterNote, 5, ["Changes from PTB"], BlockRole.PtbDelta, Category.Perks);
        var delta = AddBlock(Chapter, chapterNote, fromPtb, 5, BlockRole.PtbDelta, Category.Perks, [Nature.Unclassified], ["Sprint Burst", "Exhausted duration increased to 50 seconds (was 30 seconds)."], path: [SprintBurst]);
        AddState(SprintBurst, Chapter, delta, "Sprint Burst\nExhausted duration increased to 50 seconds (was 30 seconds).");
        var fixes = AddSection(Chapter, chapterNote, 6, ["Bug Fixes", "Perks"], BlockRole.Bugfix, Category.Other, topic: Category.Perks);
        AddBlock(Chapter, chapterNote, fixes, 6, BlockRole.Bugfix, Category.Other, [Nature.Fix], ["Fixed an issue where Sprint Burst could activate while exhausted."], mentions: [SprintBurst], topic: Category.Perks);
        var known = AddSection(Chapter, chapterNote, 7, ["Known Issues"], BlockRole.KnownIssue, Category.Other);
        AddBlock(Chapter, chapterNote, known, 7, BlockRole.KnownIssue, Category.Other, [Nature.Unclassified], ["Sprint Burst may not trigger after a locker exit."], mentions: [SprintBurst]);
        var ptbToLive = AddNote(Chapter, NoteKind.PtbToLive, "PTB-to-Live Update | The Executioner", "2026-10-01");
        AddBlock(Chapter, ptbToLive, null, 1, BlockRole.Change, Category.Perks, [Nature.Unclassified], ["Sprint Burst", "We've increased the Exhausted duration."], path: [SprintBurst]);

        var bugfix = AddPatch("10.2.1", Channel.Live, PatchType.Bugfix, null, BugfixDate);
        var bugfixNote = AddNote(bugfix, NoteKind.Main, "10.2.1 | Bugfix Patch", BugfixDate);
        var bugfixPerks = AddSection(bugfix, bugfixNote, 1, ["Survivor Perk Updates"], BlockRole.Change, Category.Perks);
        var third = AddBlock(bugfix, bugfixNote, bugfixPerks, 1, BlockRole.Change, Category.Perks, [Nature.Unclassified], SprintBurstThird.Split('\n'), path: [MegThomas, SprintBurst]);
        AddState(SprintBurst, bugfix, third, SprintBurstThird);
        var republished = AddSection(bugfix, bugfixNote, 2, ["New Killer Perks"], BlockRole.Change, Category.NewContent);
        AddBlock(bugfix, bugfixNote, republished, 2, BlockRole.Change, Category.Perks, [Nature.Addition], ["Final Verdict", "See the auras of all other Survivors for 5 seconds (was 4 seconds)."], path: [FinalVerdict], natureRule: SectionNew);
        var bugfixFixes = AddSection(bugfix, bugfixNote, 3, ["Bug Fixes"], BlockRole.Bugfix, Category.Other);
        AddBlock(bugfix, bugfixNote, bugfixFixes, 3, BlockRole.Bugfix, Category.Killers, [Nature.Fix], ["Fixed an issue where The Executioner could not mori."], mentions: [Executioner], topic: Category.Killers);
        AddBlock(bugfix, bugfixNote, bugfixFixes, 4, BlockRole.Bugfix, Category.Other, [Nature.Fix], ["Fixed an issue with Final Verdict auras."], mentions: [FinalVerdict], topic: Category.Perks);

        var hotfix = AddPatch("10.2.2", Channel.Live, PatchType.Hotfix, null, HotfixDate);
        var hotfixNote = AddNote(hotfix, NoteKind.Main, "10.2.2 | Hotfix", HotfixDate);
        var hotfixPerks = AddSection(hotfix, hotfixNote, 1, ["Survivor Perk Updates"], BlockRole.Change, Category.Perks);
        AddBlock(hotfix, hotfixNote, hotfixPerks, 1, BlockRole.Change, Category.Perks, [Nature.Unclassified], ["Quick Gambit", "Cooldown reduced to 30 seconds (was 40 seconds)."], path: [QuickGambit]);

        _database.ElementAliases.Add(new ElementAlias { Element = QuickGambit, Alias = "Bitter Gambit", Normalized = NameNormalizer.Normalize("Bitter Gambit"), UntilPatch = bugfix, Source = AliasSource.Discovered });
        // Tenu par le référentiel (CatalogSeeder) d'après NameFr.
        _database.ElementAliases.Add(new ElementAlias { Element = SprintBurst, Alias = SprintBurstFrench, Normalized = NameNormalizer.Normalize(SprintBurstFrench), Source = AliasSource.French });
        _database.IngestionRuns.Add(new IngestionRun
        {
            Kind = IngestionRunKind.Collect,
            StartedAt = DateTimeOffset.Parse("2026-11-03T18:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
            FinishedAt = DateTimeOffset.Parse("2026-11-03T18:01:00Z", System.Globalization.CultureInfo.InvariantCulture),
            Status = IngestionRunStatus.Ok,
            ChangedData = true,
        });
        await _database.SaveChangesAsync();
    }

    private void AddElements()
    {
        MegThomas = AddElement(ElementKind.Survivor, "meg-thomas", "Meg Thomas", Role.Survivor, media: new ElementMedia { Portrait = "02-survivants/meg-thomas/portrait.png" });
        SprintBurst = AddElement(ElementKind.Perk, "sprint-burst", "Sprint Burst", Role.Survivor, MegThomas, new ElementMedia { Icon = "05-perks/sprint-burst.png" });
        SprintBurst.NameFr = SprintBurstFrench;
        QuickGambit = AddElement(ElementKind.Perk, "quick-gambit", "Quick Gambit", Role.Survivor);
        GambitCharm = AddElement(ElementKind.Item, "bitter-gambit-charm", "Bitter Gambit Charm", null);
        Executioner = AddElement(ElementKind.Killer, "the-executioner", "The Executioner", Role.Killer);
        FinalVerdict = AddElement(ElementKind.Perk, "final-verdict", "Final Verdict", null, Executioner);
        ChapterElement = AddElement(ElementKind.Chapter, "ashen-requiem", "Ashen Requiem", null, media: new ElementMedia { Keyart = "07-chapitres/46-ashen-requiem/keyart.jpg" });
        ChapterElement.ChapterNumber = "46";
        AddElement(ElementKind.System, "generators", "Generators", null);
    }

    private Element AddElement(ElementKind kind, string slug, string name, Role? role, Element? owner = null, ElementMedia? media = null)
    {
        var element = new Element
        {
            Key = ElementKey.Of(kind, slug),
            Kind = kind,
            Slug = slug,
            Name = name,
            NormalizedName = NameNormalizer.Normalize(name),
            Role = role,
            Owner = owner,
            Media = media ?? ElementMedia.None,
            Origin = ElementOrigin.Catalog,
            SummaryEn = kind == ElementKind.Perk ? $"{name}, an official summary." : null,
        };
        _database.Elements.Add(element);
        return element;
    }

    private Patch AddPatch(string version, Channel channel, PatchType type, string? name, string date, string? chapterNumber = null)
    {
        var parsed = GameVersion.Parse(version);
        var patch = new Patch
        {
            Slug = PatchSlug.For(parsed, channel),
            Version = parsed.ToString(),
            VersionSort = parsed.SortKey,
            Channel = channel,
            Type = type,
            Name = name,
            ChapterNumber = chapterNumber,
            ReleasedOn = DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture),
            Complete = true,
            ParserVersion = 1,
            ParsedAt = DateTimeOffset.Parse("2026-12-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
        };
        _database.Patches.Add(patch);
        return patch;
    }

    private SourceNote AddNote(Patch patch, NoteKind kind, string title, string date)
    {
        var gid = (_nextGid++).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var hash = (_nextHash++).ToString("x64", System.Globalization.CultureInfo.InvariantCulture);
        var note = new SourceNote
        {
            Source = SourceKind.Steam,
            ExternalId = gid,
            Title = title,
            Url = $"https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/{gid}",
            PublishedAt = DateTimeOffset.Parse($"{date}T15:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
            FetchedAt = DateTimeOffset.Parse("2026-12-01T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture),
            Content = title,
            ContentSha256 = hash,
            RevisionSha256 = hash,
        };
        _database.SourceNotes.Add(note);
        _database.PatchNotes.Add(new PatchNote { Patch = patch, SourceNote = note, Kind = kind });
        return note;
    }

    private Section AddSection(Patch patch, SourceNote note, int ordinal, string[] path, BlockRole role, Category category, Category? topic = null)
    {
        var section = new Section
        {
            Patch = patch,
            SourceNote = note,
            Ordinal = ordinal,
            Label = path[^1],
            Path = [.. path],
            Role = role,
            Category = category,
            Topic = topic,
        };
        _database.Sections.Add(section);
        return section;
    }

    private ChangeBlock AddBlock(
        Patch patch,
        SourceNote note,
        Section? section,
        int ordinal,
        BlockRole role,
        Category category,
        Nature[] natures,
        string[] lines,
        Element[]? path = null,
        Element[]? mentions = null,
        Category? topic = null,
        string natureRule = "test")
    {
        var block = new ChangeBlock
        {
            Patch = patch,
            SourceNote = note,
            Section = section,
            Ordinal = ordinal,
            Role = role,
            Category = category,
            Topic = topic,
            Natures = [.. natures],
            NatureRules = [natureRule],
            FullText = lines.Length > 2,
            SearchText = string.Join('\n', lines),
            Lines = [.. lines.Select((text, index) => new ChangeLine
            {
                Ordinal = index,
                Depth = index == 0 ? 0 : 1,
                Text = text,
                Status = text.Contains("(was ", StringComparison.Ordinal) ? LineStatus.Delta : LineStatus.Unknown,
                PreviousValue = null,
                Heading = index == 0 && path is { Length: > 0 },
            })],
        };
        block.Elements.AddRange((path ?? []).Select((element, position) => new BlockElement { Element = element, Link = ElementLinkKind.Path, Position = position, Rule = "test" }));
        block.Elements.AddRange((mentions ?? []).Select((element, position) => new BlockElement { Element = element, Link = ElementLinkKind.Mention, Position = position, Rule = "test" }));
        _database.ChangeBlocks.Add(block);
        return block;
    }

    private void AddState(Element element, Patch patch, ChangeBlock block, string text) =>
        _database.ElementStates.Add(new ElementState { Element = element, Patch = patch, Block = block, Lines = [.. text.Split('\n')] });
}
