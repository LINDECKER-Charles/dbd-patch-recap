using System.ComponentModel.DataAnnotations;

namespace DbdPatchRecap.Ingestion;

/// <summary>Section de configuration <c>Ingestion</c>.</summary>
public sealed class IngestionOptions
{
    public const string SectionName = "Ingestion";

    [Range(1, int.MaxValue)]
    public int SteamAppId { get; set; } = 381210;

    [Range(1, 24 * 60)]
    public int IntervalMinutes { get; set; } = 60;

    /// <summary>User-Agent générique envoyé à Steam, sans donnée personnelle.</summary>
    [Required]
    [MinLength(1)]
    public string UserAgent { get; set; } = "DbdPatchRecap/0.1 (+ingestion)";

    [Required]
    public Uri SteamApiBaseUrl { get; set; } = new("https://api.steampowered.com/");

    /// <summary>Délai d'une tentative, réponse lue comprise (le flux complet dépasse 10 Mo).</summary>
    [Range(1, 600)]
    public int RequestTimeoutSeconds { get; set; } = 60;

    /// <summary>Tentatives par requête : erreurs réseau, délais dépassés, 429 et 5xx sont rejoués.</summary>
    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 4;

    /// <summary>Attente avant la deuxième tentative, doublée ensuite (hors <c>Retry-After</c>).</summary>
    [Range(typeof(TimeSpan), "00:00:00", "00:10:00")]
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Plafond d'une attente entre deux tentatives. Un <c>Retry-After</c> plus long fait échouer la requête au lieu de
    /// suspendre le service : la collecte suivante reprendra.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "01:00:00")]
    public TimeSpan MaxRetryDelay { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Annonces par page lors de la reprise de tout l'historique.</summary>
    [Range(1, 1000)]
    public int HistoryPageSize { get; set; } = 100;

    /// <summary>Garde-fou de la reprise d'historique (au-delà, la pagination est considérée bloquée).</summary>
    [Range(1, 10_000)]
    public int MaxHistoryPages { get; set; } = 200;

    /// <summary>
    /// Date UTC de la plus ancienne annonce du flux (app 381210 : 2016-02-04). Une reprise d'historique qui ne l'atteint
    /// pas échoue ; tant que l'archive n'y remonte pas, chaque collecte reprend tout l'historique.
    /// </summary>
    public DateOnly HistoryFloor { get; set; } = new(2016, 2, 4);

    /// <summary>Annonces récentes relues à chaque collecte après la première.</summary>
    [Range(1, 1000)]
    public int RecentCount { get; set; } = 100;
}
