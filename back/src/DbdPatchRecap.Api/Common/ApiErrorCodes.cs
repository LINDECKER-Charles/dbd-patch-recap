namespace DbdPatchRecap.Api.Common;

/// <summary>Valeurs de l'extension <c>code</c> des ProblemDetails (docs/api.md) ; stables, le front s'y branche.</summary>
internal static class ApiErrorCodes
{
    public const string InvalidInterval = "invalid-interval";
    public const string UnknownVersion = "unknown-version";
    public const string NotFound = "not-found";
    public const string InvalidQuery = "invalid-query";
    public const string RateLimited = "rate-limited";

    /// <summary>Méthode autre que GET/HEAD sur une route existante.</summary>
    public const string MethodNotAllowed = "method-not-allowed";

    /// <summary>Erreur interne ; le détail reste dans les journaux.</summary>
    public const string InternalError = "internal-error";

    public static string ForStatus(int statusCode) =>
        statusCode switch
        {
            StatusCodes.Status404NotFound => NotFound,
            StatusCodes.Status405MethodNotAllowed => MethodNotAllowed,
            StatusCodes.Status429TooManyRequests => RateLimited,
            StatusCodes.Status400BadRequest => InvalidQuery,
            _ => InternalError,
        };
}
