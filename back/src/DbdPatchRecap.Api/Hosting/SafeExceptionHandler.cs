using DbdPatchRecap.Api.Common;
using Microsoft.AspNetCore.Diagnostics;

namespace DbdPatchRecap.Api.Hosting;

/// <summary>Erreur non gérée : 500 sans détail. Le message n'est pas journalisé (il peut porter du SQL ou une saisie).</summary>
internal sealed partial class SafeExceptionHandler(IProblemDetailsService problemDetails, ILogger<SafeExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        LogUnhandled(logger, exception.GetType().FullName ?? exception.GetType().Name, httpContext.TraceIdentifier);
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = { Status = StatusCodes.Status500InternalServerError, Extensions = { [ProblemExtensions.Code] = ApiErrorCodes.InternalError } },
        }).ConfigureAwait(false);
    }

    [LoggerMessage(EventId = 5000, Level = LogLevel.Error, Message = "Erreur non gérée {ExceptionType} (trace {TraceId}).")]
    private static partial void LogUnhandled(ILogger logger, string exceptionType, string traceId);
}
