namespace DbdPatchRecap.Domain.Intervals;

public enum IntervalError
{
    None,

    /// <summary>Début absent ou donné deux fois, fin donnée deux fois, ou début après la fin.</summary>
    InvalidInterval,

    /// <summary>Version mal formée ou sans patch live publié.</summary>
    UnknownVersion,
}
