using DbdPatchRecap.Domain.Text;

namespace DbdPatchRecap.Ingestion.Tests.Domain;

public sealed class NameNormalizerTests
{
    [Theory]
    [InlineData("Sprint Burst", "sprint burst")]
    [InlineData("  Sprint   Burst ", "sprint burst")]
    [InlineData("Léry's Memorial Institute", "lery s memorial institute")]
    [InlineData("The Trickster’s Delusion", "the trickster s delusion")]
    [InlineData("Hex: No One Escapes Death", "hex no one escapes death")]
    [InlineData("Élodie Rakoto", "elodie rakoto")]
    [InlineData("All-Kill: Comeback", "all kill comeback")]
    [InlineData("Ｔｈｅ Ｎｕｒｓｅ", "the nurse")]
    [InlineData("—", "")]
    public void Names_compare_without_accents_case_or_punctuation(string name, string expected) =>
        Assert.Equal(expected, NameNormalizer.Normalize(name));

    [Theory]
    [InlineData("Barbecue & Chili", "Barbecue and Chili", "barbecue and chili")]
    [InlineData("Monitor & Abuse", "Monitor and Abuse", "monitor and abuse")]
    [InlineData("Quick&Quiet", "quick and quiet", "quick and quiet")]
    public void Ampersand_reads_as_and(string written, string spelled, string expected)
    {
        Assert.Equal(expected, NameNormalizer.Normalize(written));
        Assert.Equal(expected, NameNormalizer.Normalize(spelled));
    }
}
