using Microsoft.EntityFrameworkCore;

namespace DbdPatchRecap.Infrastructure.Persistence;

/// <summary>Lecture seule : compatible avec le rôle PostgreSQL en lecture seule de l'API.</summary>
internal sealed class DataVersionReader(RecapDbContext database) : IDataVersionReader
{
    public async Task<long> GetCurrentAsync(CancellationToken cancellationToken) =>
        await database.IngestionRuns
            .AsNoTracking()
            .Where(run => run.ChangedData)
            .MaxAsync(run => (long?)run.Id, cancellationToken)
            .ConfigureAwait(false) ?? 0L;
}
