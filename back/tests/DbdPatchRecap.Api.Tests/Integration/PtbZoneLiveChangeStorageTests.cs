using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Api.Tests.Fixtures;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Versions;
using DbdPatchRecap.Infrastructure.Catalog;
using DbdPatchRecap.Infrastructure.Ingestion;
using DbdPatchRecap.Ingestion.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace DbdPatchRecap.Api.Tests.Integration;

/// <summary>
/// Changement live rangé dans la zone PTB (parseur-steam.md §5.6) : stocké avec le rôle du bloc, sous sa section
/// <c>ptb-delta</c>, il entre dans la base du récap ; ses voisins de zone restent exclus.
/// </summary>
public sealed class PtbZoneLiveChangeStorageTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTimeOffset PublishedAt = new(2026, 3, 17, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task A_live_change_in_the_ptb_zone_is_stored_as_a_change_under_its_ptb_delta_section()
    {
        await using (var database = CreateDbContext())
        {
            await new CatalogSeeder(database).SeedAsync(CancellationToken.None);
        }

        await using (var database = CreateDbContext())
        {
            var store = new EfIngestionStore(database, new FakeTimeProvider(PublishedAt));
            var archived = await store.ArchiveAsync(
                new RawNote(SourceKind.Steam, "5123450000", "9.5.0 | All-Kill: Comeback", null, PublishedAt, "[h2]Changes from PTB[/h2]", ["patchnotes"]),
                CancellationToken.None);
            await store.ReplaceDerivedAsync(Note(archived.SourceNoteId), CancellationToken.None);
        }

        await using var check = CreateDbContext();
        var stored = await check.ChangeBlocks.Include(block => block.Section).OrderBy(block => block.Ordinal).ToListAsync();
        Assert.Equal(
            [(BlockRole.Change, BlockRole.PtbDelta), (BlockRole.PtbDelta, BlockRole.PtbDelta)],
            stored.Select(block => (block.Role, block.Section!.Role)));
        Assert.Equal([1], await check.Eligible().Where(block => block.Role == BlockRole.Change).Select(block => block.Ordinal).ToListAsync());
    }

    private static ParsedNote Note(long sourceNoteId) =>
        new(
            sourceNoteId,
            ParserVersion: 4,
            Patches: [new ParsedPatch(GameVersion.Parse("9.5.0"), Channel.Live, PatchType.Chapter, null, null, DateOnly.FromDateTime(PublishedAt.UtcDateTime), true, NoteKind.Main, Primary: true)],
            Sections: [new ParsedSection(1, null, "Changes from PTB", ["Changes from PTB"], BlockRole.PtbDelta, Category.Killers, null)],
            Blocks:
            [
                Block(1, BlockRole.Change, "ptb_zone_live", "Survivors can now reveal Ghost Face more accurately while he is within 18 meters.", "killer:the-ghost-face"),
                Block(2, BlockRole.PtbDelta, "not_a_change", "Trick Blades cooldown reduced to 2 seconds.", "killer:the-trickster"),
            ],
            ElementStates: [],
            DiscoveredElements: []);

    private static ParsedBlock Block(int ordinal, BlockRole role, string rule, string text, string element) =>
        new(
            ordinal, 1, role, Category.Killers, null, [Nature.Unclassified], [rule], null, false, false,
            [new ParsedLine(0, 0, text, LineStatus.Unknown, null, false, false)],
            [new ElementLink(element, "heading")],
            []);
}
