using System.Globalization;

namespace DbdPatchRecap.Api.Common;

/// <summary>
/// Lecture stricte des paramètres de requête : liés en texte puis analysés ici, pour qu'une valeur
/// invalide donne le code d'erreur du contrat plutôt qu'un 400 générique du framework.
/// </summary>
internal static class QueryValues
{
    /// <summary>Faux si le paramètre est répété ; <paramref name="value"/> vaut <c>null</c> s'il est absent ou vide.</summary>
    public static bool TryGetSingle(IQueryCollection query, string name, out string? value)
    {
        var values = query[name];
        value = values.Count == 1 && !string.IsNullOrWhiteSpace(values[0]) ? values[0]!.Trim() : null;
        return values.Count <= 1;
    }

    public static bool TryParseDate(string? text, out DateOnly? date)
    {
        date = null;
        if (text is null)
        {
            return true;
        }

        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        date = parsed;
        return true;
    }

    public static bool TryParseFlag(string? text, bool fallback, out bool flag)
    {
        switch (text?.ToLowerInvariant())
        {
            case null:
                flag = fallback;
                return true;
            case "true" or "1":
                flag = true;
                return true;
            case "false" or "0":
                flag = false;
                return true;
            default:
                flag = fallback;
                return false;
        }
    }

    public static bool TryParseInt(string? text, int fallback, int min, int max, out int number)
    {
        if (text is null)
        {
            number = fallback;
            return true;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out number) && number >= min && number <= max;
    }
}
