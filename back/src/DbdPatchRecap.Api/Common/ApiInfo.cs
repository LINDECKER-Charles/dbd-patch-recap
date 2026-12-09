using System.Reflection;

namespace DbdPatchRecap.Api.Common;

internal static class ApiInfo
{
    /// <summary>Version complète du build, métadonnées de source comprises (<c>0.1.0+sha</c>) quand le SDK les fournit.</summary>
    public static string Build { get; } =
        typeof(ApiInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(ApiInfo).Assembly.GetName().Version?.ToString(3)
        ?? "0.0.0";

    /// <summary>Version de l'API (<c>VersionPrefix</c> du build), sans métadonnées de source.</summary>
    public static string Version { get; } = Build.Split('+')[0];
}
