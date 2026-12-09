using DbdPatchRecap.Domain.Text;

namespace DbdPatchRecap.Ingestion.Model;

/// <summary>Invariants du contrat entre l'analyse et la persistance ; une violation est un défaut du parseur.</summary>
public static class ParsedNoteValidator
{
    public static void Validate(ParsedNote note)
    {
        ArgumentNullException.ThrowIfNull(note);
        var errors = new List<string>();

        if (note.Patches.Count > 0 && note.Patches.Count(patch => patch.Primary) != 1)
        {
            errors.Add("une note rattachée doit désigner exactement un patch principal");
        }

        if (note.Patches.Count == 0 && (note.Sections.Count > 0 || note.Blocks.Count > 0 || note.ElementStates.Count > 0))
        {
            errors.Add("une note sans patch ne porte ni section, ni bloc, ni état");
        }

        if (note.Patches.GroupBy(patch => (patch.Version, patch.Channel)).Any(group => group.Count() > 1))
        {
            errors.Add("un patch est cité deux fois");
        }

        var sectionOrdinals = Unique(note.Sections.Select(section => section.Ordinal), "section", errors);
        errors.AddRange(note.Sections
            .Where(section => section.ParentOrdinal is { } parent && (parent == section.Ordinal || !sectionOrdinals.Contains(parent)))
            .Select(section => $"section {section.Ordinal} : parent {section.ParentOrdinal} inconnu"));

        var blockOrdinals = Unique(note.Blocks.Select(block => block.Ordinal), "bloc", errors);
        foreach (var block in note.Blocks)
        {
            ValidateBlock(block, sectionOrdinals, errors);
        }

        errors.AddRange(note.ElementStates
            .Where(state => !blockOrdinals.Contains(state.BlockOrdinal))
            .Select(state => $"état de {state.ElementKey} : bloc {state.BlockOrdinal} inconnu"));

        foreach (var element in note.DiscoveredElements)
        {
            if (!ElementKey.TryParse(element.Key, out var kind, out _) || kind != element.Kind)
            {
                errors.Add($"élément découvert {element.Key} : clé incohérente avec son type");
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException($"Note {note.SourceNoteId} invalide : {string.Join(" ; ", errors)}.");
        }
    }

    private static void ValidateBlock(ParsedBlock block, HashSet<int> sectionOrdinals, List<string> errors)
    {
        if (block.SectionOrdinal is { } section && !sectionOrdinals.Contains(section))
        {
            errors.Add($"bloc {block.Ordinal} : section {section} inconnue");
        }

        if (block.Natures.Count == 0)
        {
            errors.Add($"bloc {block.Ordinal} : aucune nature");
        }

        if (block.Lines.Count == 0)
        {
            errors.Add($"bloc {block.Ordinal} : aucune ligne");
        }

        if (block.Lines.Select(line => line.Ordinal).Distinct().Count() != block.Lines.Count)
        {
            errors.Add($"bloc {block.Ordinal} : rangs de lignes en double");
        }
    }

    private static HashSet<int> Unique(IEnumerable<int> ordinals, string label, List<string> errors)
    {
        var seen = new HashSet<int>();
        errors.AddRange(ordinals.Where(ordinal => !seen.Add(ordinal)).Select(ordinal => $"{label} {ordinal} en double"));
        return seen;
    }
}
