using System.Text.Json;
using DbdPatchRecap.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DbdPatchRecap.Infrastructure.Persistence.Conversions;

/// <summary>Colonnes <c>jsonb</c> lues et écrites en texte JSON camelCase.</summary>
internal static class JsonbConversions
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    public static PropertyBuilder<ElementMedia> IsJsonbMedia(this PropertyBuilder<ElementMedia> property) =>
        property
            .HasColumnType("jsonb")
            .HasConversion(
                media => JsonSerializer.Serialize(media, Options),
                json => JsonSerializer.Deserialize<ElementMedia>(json, Options) ?? ElementMedia.None);

    public static PropertyBuilder<List<string>> IsJsonbStringList(this PropertyBuilder<List<string>> property) =>
        property
            .HasColumnType("jsonb")
            .HasConversion(
                lines => JsonSerializer.Serialize(lines, Options),
                json => JsonSerializer.Deserialize<List<string>>(json, Options) ?? new List<string>(),
                new ValueComparer<List<string>>(
                    (left, right) => left!.SequenceEqual(right!),
                    lines => lines.Aggregate(0, (hash, line) => HashCode.Combine(hash, line.GetHashCode(StringComparison.Ordinal))),
                    lines => lines.ToList()));
}
