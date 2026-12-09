using DbdPatchRecap.Domain.Text;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace DbdPatchRecap.Infrastructure.Persistence.Conversions;

/// <summary>Énumération stockée en texte kebab-case, identique au JSON de l'API.</summary>
internal sealed class EnumTextConverter<TEnum>() : ValueConverter<TEnum, string>(
    value => EnumText.ToText(value),
    text => EnumText.Parse<TEnum>(text))
    where TEnum : struct, Enum;
