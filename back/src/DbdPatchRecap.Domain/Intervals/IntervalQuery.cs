namespace DbdPatchRecap.Domain.Intervals;

/// <summary>Bornes demandées par le joueur, telles que reçues : une date ou une version live par borne.</summary>
public sealed record IntervalQuery(DateOnly? From, string? FromVersion, DateOnly? To, string? ToVersion);
