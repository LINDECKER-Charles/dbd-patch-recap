using DbdPatchRecap.Api.Features.Elements;

namespace DbdPatchRecap.Api.Tests.Unit;

public sealed class WordDiffTests
{
    [Fact]
    public void Changed_words_are_deleted_before_and_inserted_after()
    {
        var diff = WordDiff.Compute("Causes Exhausted for 60 seconds.", "Causes Exhausted for 40 seconds.");

        Assert.Equal(
            [("Causes Exhausted for ", DiffOp.Equal), ("60", DiffOp.Delete), (" seconds.", DiffOp.Equal)],
            diff.Before.Select(segment => (segment.Text, segment.Op)));
        Assert.Equal(
            [("Causes Exhausted for ", DiffOp.Equal), ("40", DiffOp.Insert), (" seconds.", DiffOp.Equal)],
            diff.After.Select(segment => (segment.Text, segment.Op)));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("", "Sprint Burst")]
    [InlineData("Sprint Burst", "")]
    [InlineData("Same text.\nSecond line.", "Same text.\nSecond line.")]
    [InlineData("Sprint Burst\nBreak into a sprint at 150% for 3 seconds.", "Sprint Burst\nWhen starting to run, sprint at 150% for 2 seconds.\nNew line (NEW).")]
    [InlineData("a  b\t c", "a b c d")]
    [InlineData("Hex: Ruin — 200% regression", "Hex: Ruin – 150 % regression, don't")]
    public void Each_side_recomposes_its_text_exactly(string before, string after)
    {
        var diff = WordDiff.Compute(before, after);

        Assert.Equal(before, string.Concat(diff.Before.Select(segment => segment.Text)));
        Assert.Equal(after, string.Concat(diff.After.Select(segment => segment.Text)));
        Assert.DoesNotContain(diff.Before, segment => segment.Op == DiffOp.Insert);
        Assert.DoesNotContain(diff.After, segment => segment.Op == DiffOp.Delete);
    }

    [Fact]
    public void Identical_texts_are_a_single_equal_segment_per_side()
    {
        var diff = WordDiff.Compute("Sprint Burst", "Sprint Burst");

        Assert.Equal(new DiffSegmentDto("Sprint Burst", DiffOp.Equal), Assert.Single(diff.Before));
        Assert.Equal(new DiffSegmentDto("Sprint Burst", DiffOp.Equal), Assert.Single(diff.After));
    }

    [Fact]
    public void A_shared_blank_between_two_changes_joins_the_change()
    {
        var diff = WordDiff.Compute("for 60 seconds", "for 40 turns");

        Assert.Equal([("for ", DiffOp.Equal), ("60 seconds", DiffOp.Delete)], diff.Before.Select(segment => (segment.Text, segment.Op)));
        Assert.Equal([("for ", DiffOp.Equal), ("40 turns", DiffOp.Insert)], diff.After.Select(segment => (segment.Text, segment.Op)));
    }

    [Fact]
    public void Decimal_numbers_and_contractions_are_single_words()
    {
        Assert.Equal(["2.5", " ", "don't", " ", "(", "was", " ", "3", ")"], WordDiff.Tokenize("2.5 don't (was 3)"));
    }

    [Fact]
    public void An_oversized_divergent_middle_is_marked_as_a_whole()
    {
        var count = (int)Math.Sqrt(WordDiff.MaxMatrixCells) + 10;
        var before = "start " + string.Join(' ', Enumerable.Range(0, count).Select(index => $"a{index}")) + " end";
        var after = "start " + string.Join(' ', Enumerable.Range(0, count).Select(index => $"b{index}")) + " end";

        var diff = WordDiff.Compute(before, after);

        Assert.Equal(before, string.Concat(diff.Before.Select(segment => segment.Text)));
        Assert.Equal(3, diff.Before.Count);
        Assert.Equal(DiffOp.Delete, diff.Before[1].Op);
    }

    [Fact]
    public void Unmarked_text_is_one_equal_segment()
    {
        Assert.Equal([new DiffSegmentDto("Sprint Burst", DiffOp.Equal)], WordDiff.Unmarked("Sprint Burst"));
        Assert.Empty(WordDiff.Unmarked(string.Empty));
    }
}
