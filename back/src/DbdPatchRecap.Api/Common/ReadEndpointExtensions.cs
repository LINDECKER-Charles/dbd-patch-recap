namespace DbdPatchRecap.Api.Common;

internal static class ReadEndpointExtensions
{
    private static readonly string[] ReadMethods = [HttpMethods.Get, HttpMethods.Head];

    /// <summary>Route de lecture servie en GET et en HEAD, comme l'exige le contrat ; Kestrel omet le corps en HEAD.</summary>
    public static RouteHandlerBuilder MapRead(this IEndpointRouteBuilder endpoints, string pattern, Delegate handler) =>
        endpoints.MapMethods(pattern, ReadMethods, handler);
}
