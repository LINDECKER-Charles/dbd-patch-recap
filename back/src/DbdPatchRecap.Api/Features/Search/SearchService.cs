using DbdPatchRecap.Api.Features.Recap;
using DbdPatchRecap.Api.Features.Shared;
using DbdPatchRecap.Domain.Enums;
using DbdPatchRecap.Domain.Text;
using DbdPatchRecap.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Api.Features.Search;

/// <summary>
/// Recherche (UC4, F7). Éléments : noms, anciens noms et noms français sous leur forme normalisée (sans accents ni
/// casse, celle des colonnes indexées en trigrammes), classés exact, puis préfixe (du nom ou d'un de
/// ses mots), puis similarité <c>pg_trgm</c> ; à rang exact, une compétence passe en tête. Les enfants
/// d'un élément trouvé par nom exact ou préfixe suivent, en correspondance <c>owner</c>.
/// Changements : plein texte anglais sur les blocs, extrait par <c>ts_headline</c> sur les lignes de contenu
/// (la ligne de tête qui ne fait que nommer l'élément du bloc est écartée, il est déjà affiché). Patchs :
/// version ou nom.
/// </summary>
internal sealed class SearchService(RecapDbContext database, BlockReader blocks)
{
    private const int ExactTier = 3;
    private const int PrefixTier = 2;
    private const string HeadlineOptions = "StartSel=⟦, StopSel=⟧, MaxWords=30, MinWords=12, ShortWord=2, MaxFragments=1, FragmentDelimiter=\" … \"";

    private static readonly string[] ExcludedRoles = [.. BlockQueries.HistoryExcludedRoles.Select(EnumText.ToText)];
    private static readonly string FrenchSource = EnumText.ToText(AliasSource.French);

    public async Task<SearchResultDto> SearchAsync(string query, int limit, ReferenceData reference, CancellationToken cancellationToken)
    {
        var term = NameNormalizer.Normalize(query);
        var elements = term.Length == 0 ? [] : await SearchElementsAsync(term, limit, reference, cancellationToken).ConfigureAwait(false);
        var changes = await SearchChangesAsync(query, limit, reference, cancellationToken).ConfigureAwait(false);
        return new SearchResultDto(query, elements, changes, SearchPatches(query, term, limit, reference));
    }

    private async Task<List<ElementHitDto>> SearchElementsAsync(string term, int limit, ReferenceData reference, CancellationToken cancellationToken)
    {
        var prefix = EscapeLike(term) + "%";
        var wordPrefix = "% " + prefix;
        var rows = await database.Database
            .SqlQuery<ElementCandidateRow>($"""
                WITH hits AS (
                    SELECT e.id AS element_id, FALSE AS via_alias, FALSE AS french, NULL::text AS alias,
                           CASE WHEN e.normalized_name = {term} THEN 3
                                WHEN e.normalized_name LIKE {prefix} OR e.normalized_name LIKE {wordPrefix} THEN 2
                                ELSE 1 END AS tier,
                           similarity(e.normalized_name, {term})::double precision AS score
                    FROM elements e
                    WHERE e.normalized_name = {term} OR e.normalized_name LIKE {prefix} OR e.normalized_name LIKE {wordPrefix} OR e.normalized_name % {term}
                    UNION ALL
                    SELECT a.element_id, TRUE, a.source = {FrenchSource}, a.alias,
                           CASE WHEN a.normalized = {term} THEN 3
                                WHEN a.normalized LIKE {prefix} OR a.normalized LIKE {wordPrefix} THEN 2
                                ELSE 1 END,
                           similarity(a.normalized, {term})::double precision
                    FROM element_aliases a
                    WHERE a.normalized = {term} OR a.normalized LIKE {prefix} OR a.normalized LIKE {wordPrefix} OR a.normalized % {term}
                )
                SELECT DISTINCT ON (element_id) element_id, via_alias, french, alias, tier, score
                FROM hits
                ORDER BY element_id, tier DESC, via_alias, score DESC
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var direct = rows
            .Where(row => reference.ElementsById.ContainsKey(row.ElementId))
            .Select(row => (Row: row, Element: reference.ElementsById[row.ElementId]))
            .OrderByDescending(hit => hit.Row.Tier)
            .ThenByDescending(hit => hit.Row.Tier == ExactTier && hit.Element.Kind == ElementKind.Perk)
            .ThenByDescending(hit => hit.Row.Score)
            .ThenBy(hit => hit.Element.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(hit => hit.Element.Key, StringComparer.Ordinal)
            .ToList();
        var found = direct.Select(hit => hit.Element.Id).ToHashSet();
        var owned = direct
            .Where(hit => hit.Row.Tier >= PrefixTier)
            .SelectMany(hit => reference.ChildrenOf(hit.Element.Id).OrderBy(child => child.Name, StringComparer.OrdinalIgnoreCase))
            .Where(child => found.Add(child.Id))
            .Select(child => new ElementHitDto(child.Ref, SearchMatch.Owner, null, child.ChangeCount));

        return [.. direct
            .Select(hit => new ElementHitDto(
                hit.Element.Ref,
                MatchOf(hit.Row),
                hit.Row.ViaAlias ? hit.Row.Alias : null,
                hit.Element.ChangeCount))
            .Concat(owned)
            .Take(limit)];
    }

    private async Task<List<ChangeHitDto>> SearchChangesAsync(string query, int limit, ReferenceData reference, CancellationToken cancellationToken)
    {
        var start = HighlightedSnippet.StartMarker.ToString();
        var stop = HighlightedSnippet.StopMarker.ToString();
        var hits = await database.Database
            .SqlQuery<ChangeCandidateRow>($"""
                SELECT ranked.id AS block_id,
                       ts_headline('english', replace(replace(coalesce(content.text, b.search_text), {start}, ''), {stop}, ''), websearch_to_tsquery('english', {query}), {HeadlineOptions}) AS headline,
                       ranked.rank AS rank
                FROM (
                    SELECT b.id, ts_rank_cd(b.search_vector, q.query)::double precision AS rank, p.released_on
                    FROM change_blocks b
                    JOIN source_notes n ON n.id = b.source_note_id
                    JOIN patches p ON p.id = b.patch_id
                    CROSS JOIN websearch_to_tsquery('english', {query}) AS q(query)
                    WHERE b.search_vector @@ q.query
                      AND n.superseded_by_id IS NULL
                      AND b.role <> ALL({ExcludedRoles})
                    ORDER BY rank DESC, p.released_on DESC, b.id DESC
                    LIMIT {limit}
                ) ranked
                JOIN change_blocks b ON b.id = ranked.id
                LEFT JOIN LATERAL (
                    SELECT substr(b.search_text, char_length(heading.text) + 2) AS text
                    FROM change_lines heading
                    JOIN block_elements target ON target.block_id = b.id AND target.link = 'path'
                    JOIN elements e ON e.id = target.element_id
                    WHERE heading.block_id = b.id
                      AND heading.ordinal = 0
                      AND heading.heading
                      AND starts_with(b.search_text, heading.text || chr(10))
                      AND NOT EXISTS (SELECT 1 FROM block_elements later WHERE later.block_id = b.id AND later.link = 'path' AND later.position > target.position)
                      AND e.normalized_name = btrim(regexp_replace(lower(unaccent(heading.text)), '[^[:alnum:]]+', ' ', 'g'))
                    LIMIT 1
                ) content ON TRUE
                ORDER BY ranked.rank DESC, ranked.released_on DESC, ranked.id DESC
                """)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (hits.Count == 0)
        {
            return [];
        }

        var ids = hits.Select(hit => hit.BlockId).ToList();
        var loaded = (await blocks.ReadAsync(database.ChangeBlocks.Where(block => ids.Contains(block.Id)), reference, cancellationToken).ConfigureAwait(false))
            .ToDictionary(block => block.Id);
        return [.. hits
            .Where(hit => loaded.ContainsKey(hit.BlockId))
            .Select(hit =>
            {
                var block = loaded[hit.BlockId].Dto;
                var (snippet, highlights) = HighlightedSnippet.Parse(hit.Headline);
                return new ChangeHitDto(block, RecapAssembler.TargetOf(block), snippet, highlights);
            })];
    }

    private static List<PatchRefDto> SearchPatches(string query, string term, int limit, ReferenceData reference)
    {
        var version = query.Trim().ToLowerInvariant();
        return [.. reference.Patches
            .Reverse()
            .Where(patch =>
                patch.Version.StartsWith(version, StringComparison.Ordinal)
                || patch.Slug.Equals(version, StringComparison.Ordinal)
                || (term.Length > 0 && patch.Name is not null && NameNormalizer.Normalize(patch.Name).Contains(term, StringComparison.Ordinal)))
            .Take(limit)
            .Select(patch => patch.Ref)];
    }

    private static SearchMatch MatchOf(ElementCandidateRow row) =>
        !row.ViaAlias ? SearchMatch.Name : row.French ? SearchMatch.FrenchName : SearchMatch.Alias;

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);

    private sealed record ElementCandidateRow(long ElementId, bool ViaAlias, bool French, string? Alias, int Tier, double Score);

    private sealed record ChangeCandidateRow(long BlockId, string Headline, double Rank);
}
