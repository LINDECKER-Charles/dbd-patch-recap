using System.Text;
using System.Text.RegularExpressions;

namespace DbdPatchRecap.Api.Features.Elements;

internal enum DiffOp
{
    Equal,
    Delete,
    Insert,
}

internal sealed record DiffSegmentDto(string Text, DiffOp Op);

/// <summary>Côté avant (<c>equal</c>/<c>delete</c>) et côté après (<c>equal</c>/<c>insert</c>) d'un diff.</summary>
internal sealed record WordDiffResult(IReadOnlyList<DiffSegmentDto> Before, IReadOnlyList<DiffSegmentDto> After);

/// <summary>
/// Diff mot à mot (plus longue sous-suite commune sur des jetons mots, nombres, ponctuation et
/// blancs). Chaque côté se recompose exactement en concaténant ses segments. Un blanc commun pris
/// entre deux jetons modifiés rejoint la modification, pour ne pas émietter le marquage.
/// </summary>
internal static partial class WordDiff
{
    /// <summary>Au-delà, le milieu divergent est marqué en bloc plutôt que calculé (textes d'éléments : quelques centaines de jetons).</summary>
    internal const long MaxMatrixCells = 4_000_000;

    public static WordDiffResult Compute(string before, string after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);

        var left = Tokenize(before);
        var right = Tokenize(after);
        var prefix = 0;
        while (prefix < left.Count && prefix < right.Count && left[prefix] == right[prefix])
        {
            prefix++;
        }

        var suffix = 0;
        while (suffix < left.Count - prefix && suffix < right.Count - prefix && left[^(suffix + 1)] == right[^(suffix + 1)])
        {
            suffix++;
        }

        var leftMiddle = left.GetRange(prefix, left.Count - prefix - suffix);
        var rightMiddle = right.GetRange(prefix, right.Count - prefix - suffix);
        var (leftKept, rightKept) = CommonSubsequence(leftMiddle, rightMiddle);

        var leftOps = new List<(string Token, bool Changed)>(left.Count);
        var rightOps = new List<(string Token, bool Changed)>(right.Count);
        leftOps.AddRange(left.Take(prefix).Select(token => (token, false)));
        rightOps.AddRange(right.Take(prefix).Select(token => (token, false)));
        leftOps.AddRange(leftMiddle.Select((token, index) => (token, !leftKept[index])));
        rightOps.AddRange(rightMiddle.Select((token, index) => (token, !rightKept[index])));
        leftOps.AddRange(left.Skip(left.Count - suffix).Select(token => (token, false)));
        rightOps.AddRange(right.Skip(right.Count - suffix).Select(token => (token, false)));

        return new WordDiffResult(ToSegments(leftOps, DiffOp.Delete), ToSegments(rightOps, DiffOp.Insert));
    }

    /// <summary>Texte non comparé : un seul segment <c>equal</c>, ou aucun pour un texte vide.</summary>
    public static IReadOnlyList<DiffSegmentDto> Unmarked(string text) =>
        string.IsNullOrEmpty(text) ? [] : [new DiffSegmentDto(text, DiffOp.Equal)];

    internal static List<string> Tokenize(string text) => [.. TokenPattern().Matches(text).Select(match => match.Value)];

    private static (bool[] Left, bool[] Right) CommonSubsequence(List<string> left, List<string> right)
    {
        var leftKept = new bool[left.Count];
        var rightKept = new bool[right.Count];
        if (left.Count == 0 || right.Count == 0 || (long)left.Count * right.Count > MaxMatrixCells)
        {
            return (leftKept, rightKept);
        }

        var lengths = new int[left.Count + 1, right.Count + 1];
        for (var i = left.Count - 1; i >= 0; i--)
        {
            for (var j = right.Count - 1; j >= 0; j--)
            {
                lengths[i, j] = left[i] == right[j] ? lengths[i + 1, j + 1] + 1 : Math.Max(lengths[i + 1, j], lengths[i, j + 1]);
            }
        }

        for (int i = 0, j = 0; i < left.Count && j < right.Count;)
        {
            if (left[i] == right[j])
            {
                leftKept[i++] = true;
                rightKept[j++] = true;
            }
            else if (lengths[i + 1, j] >= lengths[i, j + 1])
            {
                i++;
            }
            else
            {
                j++;
            }
        }

        return (leftKept, rightKept);
    }

    private static List<DiffSegmentDto> ToSegments(List<(string Token, bool Changed)> ops, DiffOp changedOp)
    {
        for (var index = 1; index < ops.Count - 1; index++)
        {
            if (!ops[index].Changed && ops[index - 1].Changed && ops[index + 1].Changed && string.IsNullOrWhiteSpace(ops[index].Token))
            {
                ops[index] = (ops[index].Token, true);
            }
        }

        var segments = new List<DiffSegmentDto>();
        var text = new StringBuilder();
        for (var index = 0; index < ops.Count; index++)
        {
            text.Append(ops[index].Token);
            if (index == ops.Count - 1 || ops[index + 1].Changed != ops[index].Changed)
            {
                segments.Add(new DiffSegmentDto(text.ToString(), ops[index].Changed ? changedOp : DiffOp.Equal));
                text.Clear();
            }
        }

        return segments;
    }

    // Blancs ; mots et nombres (2.5 et don't restent entiers) ; tout autre signe, isolé.
    [GeneratedRegex(@"\s+|[\p{L}\p{N}]+(?:[.,'’][\p{L}\p{N}]+)*|[^\s\p{L}\p{N}]", RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();
}
