using System.Diagnostics;
using DbdPatchRecap.Api.Common;
using Microsoft.AspNetCore.WebUtilities;

namespace DbdPatchRecap.Api.Hosting;

internal static class ProblemDetailsSetup
{
    public static IServiceCollection AddApiProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            var status = problem.Status ?? context.HttpContext.Response.StatusCode;
            // Le contrat exige type, title et status sur toute erreur ; le framework ne connaît pas tous les statuts (429).
            problem.Status = status;
            problem.Title ??= ReasonPhrases.GetReasonPhrase(status);
            problem.Type ??= TypeFor(status);
            var extensions = problem.Extensions;
            extensions[ProblemExtensions.TraceId] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
            if (!extensions.ContainsKey(ProblemExtensions.Code))
            {
                extensions[ProblemExtensions.Code] = ApiErrorCodes.ForStatus(status);
            }
        });
        services.AddExceptionHandler<SafeExceptionHandler>();
        return services;
    }

    /// <summary>Référence du statut (RFC 9457 §4.2.1 : <c>about:blank</c> quand le statut suffit).</summary>
    internal static string TypeFor(int status) =>
        status == StatusCodes.Status429TooManyRequests ? "https://tools.ietf.org/html/rfc6585#section-4" : "about:blank";
}
