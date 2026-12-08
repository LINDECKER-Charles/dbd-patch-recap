using DbdPatchRecap.Api.Common.Caching;
using DbdPatchRecap.Domain.Intervals;

namespace DbdPatchRecap.Api.Features.Shared;

/// <summary>Données de référence de la version courante et date du jour, communes à toutes les lectures d'une requête.</summary>
internal sealed class ReadContext(DataVersionAccessor versions, ReferenceDataSource source, TimeProvider timeProvider)
{
    public DateOnly Today => UtcDate.Today(timeProvider);

    public async Task<ReferenceData> ReferenceAsync(CancellationToken cancellationToken)
    {
        var version = await versions.GetAsync(cancellationToken).ConfigureAwait(false);
        return await source.GetAsync(version, cancellationToken).ConfigureAwait(false);
    }
}
