using System.Text.Json;
using System.Text.Json.Serialization;

namespace DbdPatchRecap.Api.Hosting.Json;

/// <summary>JSON du contrat : camelCase, valeurs nulles écrites, énumérations kebab-case, horodatages UTC en <c>Z</c>.</summary>
internal static class JsonSetup
{
    public static IServiceCollection AddApiJson(this IServiceCollection services) =>
        services.ConfigureHttpJsonOptions(options => Apply(options.SerializerOptions));

    internal static void Apply(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        options.Converters.Add(new KebabCaseEnumConverterFactory());
        options.Converters.Add(new UtcTimestampConverter());
    }
}
