using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Ingestion.Model;
using DbdPatchRecap.Ingestion.Titles;

namespace DbdPatchRecap.Ingestion.Tests.Titles;

public sealed class TitleClassifierTests
{
    [Theory]
    [InlineData("Patch 1.0.1 is out!", NoteClass.Live, "1.0.1", PatchType.Bugfix, null)]
    [InlineData("Public Test Build Access - 1.1.2 Patch", NoteClass.Ptb, "1.1.2", PatchType.Ptb, null)]
    [InlineData("Updates 1.2.0 & 1.2.1", NoteClass.Live, "1.2.1", PatchType.Bugfix, null)]
    [InlineData("THE MID-CHAPTER 2.1.0 UPDATE IS LIVE!", NoteClass.Live, "2.1.0", PatchType.MidChapter, null)]
    [InlineData("PTB update 2.0.1a", NoteClass.Ptb, "2.0.1a", PatchType.Ptb, null)]
    [InlineData("PTB 2.2.0 is now closed!", NoteClass.Other, "2.2.0", null, null)]
    [InlineData("The New Nightmare | 3.1.0 PTB is now live", NoteClass.Ptb, "3.1.0", PatchType.Ptb, "The New Nightmare")]
    [InlineData("Developer Update | August 2019", NoteClass.DevUpdate, null, null, null)]
    [InlineData("3.3.0 PTB: The Archives Survey", NoteClass.Other, "3.3.0", null, null)]
    [InlineData("The hotfix 3.3.2 is starting to roll out shortly!", NoteClass.Live, "3.3.2", PatchType.Hotfix, null)]
    [InlineData("6.1.2/6.1.3 | BUGFIX PATCH", NoteClass.Live, "6.1.3", PatchType.Bugfix, null)]
    [InlineData("9.0.0 | Five Nights at Freddy's", NoteClass.Live, "9.0.0", PatchType.Chapter, "Five Nights at Freddy's")]
    [InlineData("10.3.0 | Terrifier PTB Patch Notes", NoteClass.Ptb, "10.3.0", PatchType.Ptb, "Terrifier")]
    [InlineData("10.3.0 | Terrifier Patch Notes", NoteClass.Live, "10.3.0", PatchType.Chapter, "Terrifier")]
    [InlineData("10.3.1 | Bugfix Patch", NoteClass.Live, "10.3.1", PatchType.Bugfix, null)]
    [InlineData("PTB-to-Live Update | The Terrifier", NoteClass.PtbToLive, null, null, "The Terrifier")]
    [InlineData("10.2.2a Backend Bugfix Patch", NoteClass.Live, "10.2.2a", PatchType.Backend, null)]
    [InlineData("10.2.0 | Mid-Chapter", NoteClass.Live, "10.2.0", PatchType.MidChapter, null)]
    [InlineData("10.0.1", NoteClass.Live, "10.0.1", PatchType.Bugfix, null)]
    public void Title_gives_class_version_type_and_name(string title, NoteClass noteClass, string? version, PatchType? type, string? name)
    {
        var classification = TitleClassifier.Classify(title);

        Assert.Equal(noteClass, classification.Class);
        Assert.Equal(version, classification.Versions.Count > 0 ? classification.Versions[0].ToString() : null);
        Assert.Equal(type, classification.Type);
        Assert.Equal(name, classification.Name);
    }

    [Fact]
    public void Every_fixture_title_is_a_patch_note()
    {
        foreach (var fixture in Support.SteamFixtures.All)
        {
            var classification = new TitleClassifier().Classify(Support.SteamFixtures.Archived(fixture));
            Assert.Contains(classification.Class, (NoteClass[])[NoteClass.Live, NoteClass.Ptb, NoteClass.PtbToLive]);
        }
    }
}
