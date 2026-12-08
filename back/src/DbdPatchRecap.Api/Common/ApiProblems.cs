namespace DbdPatchRecap.Api.Common;

/// <summary>Réponses d'erreur RFC 9457 ; <c>traceId</c> est ajouté par <see cref="Hosting.ProblemDetailsSetup"/>.</summary>
internal static class ApiProblems
{
    public static IResult BadRequest(string code, string detail) => Problem(StatusCodes.Status400BadRequest, code, detail);

    public static IResult NotFound(string detail) => Problem(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound, detail);

    public static IResult Problem(int statusCode, string code, string detail) =>
        TypedResults.Problem(
            statusCode: statusCode,
            detail: detail,
            extensions: new Dictionary<string, object?> { [ProblemExtensions.Code] = code });
}
