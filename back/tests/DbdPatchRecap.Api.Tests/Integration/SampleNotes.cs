using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Ingestion.Model;

namespace DbdPatchRecap.Api.Tests.Integration;

/// <summary>Résultats d'analyse construits à la main, au format du contrat ingestion → persistance.</summary>
internal static class SampleNotes
{
    public const string DiscoveredAddon = "addon:bad-man-s-last-breath";

    public static ParsedNote Bugfix(long sourceNoteId) =>
        new(
            sourceNoteId,
            ParserVersion: 1,
            Patches: [new ParsedPatch(GameVersion.Parse("10.3.1"), Channel.Live, PatchType.Bugfix, null, null, new DateOnly(2026, 12, 1), true, NoteKind.Main, Primary: true)],
            Sections:
            [
                new ParsedSection(1, null, "Perks", ["Perks"], BlockRole.Change, Category.Perks, null),
                new ParsedSection(2, 1, "Survivor Perks", ["Perks", "Survivor Perks"], BlockRole.Change, Category.Perks, null),
            ],
            Blocks:
            [
                new ParsedBlock(
                    1, 2, BlockRole.Change, Category.Perks, null, [Nature.Unclassified], ["section_update"], Nature.Buff, false, true,
                    [
                        new ParsedLine(0, 0, "Sprint Burst", LineStatus.Context, null, false, true),
                        new ParsedLine(1, 1, "Run at 150 % speed (was 150 %).", LineStatus.Delta, "150 %", false, false),
                    ],
                    [new ElementLink("survivor:meg-thomas", "owner"), new ElementLink("perk:sprint-burst", "heading")],
                    []),
                MentionOnly("killer:the-nurse", DiscoveredAddon),
            ],
            ElementStates: [new ElementStateSnapshot("perk:sprint-burst", 1, ["Sprint Burst", "Run at 150 % speed (was 150 %)."])],
            DiscoveredElements: [new DiscoveredElement(DiscoveredAddon, ElementKind.Addon, "Bad Man's Last Breath", Role.Killer, "killer:the-nurse")]);

    public static ParsedBlock MentionOnly(params string[] keys) =>
        new(
            2, null, BlockRole.Bugfix, Category.Killers, Category.Killers, [Nature.Fix], ["fixed_prefix"], null, false, false,
            [new ParsedLine(0, 0, "Fixed an issue with The Nurse's blink.", LineStatus.Unknown, null, false, false)],
            [],
            [.. keys.Select(key => new ElementLink(key, "gazetteer")), new ElementLink(keys[0], "gazetteer")]);
}
