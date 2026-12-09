using System.Text.RegularExpressions;

namespace DbdPatchRecap.Ingestion.Analysis;

/// <summary>Annotations de changement d'une ligne : <c>(was …)</c>, <c>(NEW)</c>, différé (parseur-steam.md §8.2, §2.2).</summary>
internal static partial class DeltaMarkers
{
    /// <summary>La ligne porte un marqueur de delta : valeur précédente ou nouveauté signalée.</summary>
    public static bool IsDelta(string text) => NewMarker().IsMatch(text) || WasMarker().IsMatch(text);

    /// <summary>Contenu de <c>(was …)</c> / <c>(previously …)</c> / <c>(up from …)</c> / <c>(down from …)</c> : une annotation, jamais l'état qui fait foi.</summary>
    public static string? PreviousValue(string text) =>
        PreviousValuePattern().Match(text) is { Success: true } match ? match.Groups["value"].Value.Trim() : null;

    /// <summary>Changement annoncé pour une version future (« CHANGE WILL BE IMPLEMENTED IN BUGFIX PATCH 3 »).</summary>
    public static bool IsDeferred(string text) => Deferred().IsMatch(text);

    /// <summary>
    /// Texte de description sans puce texte (« - Exit Gates… », 8.5.1), ni annotations de delta, de refonte, de retrait
    /// partiel, de renommage (« (formerly, “Ultrasonic Trap Speaker”) », 7.3.0) ou de changement en fin de ligne
    /// (« (Changed from PTB; …) », 6.6.0 ; « (now grants the ability to self-heal) », 10.2.0 ; « (slightly adjusted
    /// functionality) », 7.5.1) : base des états complets (ADR 0006).
    /// </summary>
    public static string WithoutAnnotations(string text)
    {
        var stripped = ChangeNote().Replace(Annotation().Replace(TextBullet().Replace(text, string.Empty), string.Empty), string.Empty);
        return DoubledStop().Replace(Spaces().Replace(stripped, " ").Trim(), ".");
    }

    [GeneratedRegex(@"\((?:new|new functionality|new effect|added)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NewMarker();

    [GeneratedRegex(@"\((?:was|previously|up from|down from|from)\b[^)]*\)|\bwas [\d.]+|\bfrom [\d.]+\s*\S*\s+to [\d.]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WasMarker();

    [GeneratedRegex(@"\((?:was|previously|up from|down from)\s+(?<value>[^)]*)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PreviousValuePattern();

    [GeneratedRegex(@"\bwill be implemented in\b|\bwill (?:take effect|go live) (?:in|with) (?:the )?(?:next|upcoming|bugfix|a future)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Deferred();

    [GeneratedRegex(@"\s*\((?:was|previously|up from|down from|removed)\b[^)]*\)|\s*\((?:new|new functionality|new effect|added|rework|reworked)\)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Annotation();

    // « (instead of 60%) » n'en est pas une : elle porte la valeur courante, la garde de journal la voit (FullTextRules).
    [GeneratedRegex(@"\s*\(formerly\b[^)]*\)|\s*\((?=[^)]*\b(?:now|changed?|added|updated|adjusted|increased|decreased|reduced|from ptb)\b)[^)]*\)(?=\s*[.:]?\s*$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChangeNote();

    [GeneratedRegex(@"^\s*[-–•]\s+", RegexOptions.CultureInvariant)]
    private static partial Regex TextBullet();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();

    /// <summary>Point final doublé par le retrait d'une annotation placée entre deux points (« by 8. (was 4). »).</summary>
    [GeneratedRegex(@"(?<!\.)\.\s*\.$", RegexOptions.CultureInvariant)]
    private static partial Regex DoubledStop();
}
