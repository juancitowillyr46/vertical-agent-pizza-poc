using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PizzaAgent.Api.Infrastructure.Database;

/// <summary>snake_case codes of the enums (<c>OnTheWay</c> ↔ <c>on_the_way</c>), the same ones the JSON contract uses.</summary>
internal static class SnakeCaseEnum
{
    public static string ToCode<T>(T value)
        where T : struct, Enum =>
        JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());

    /// <summary>SQL of a <c>check</c> constraint that only accepts the codes of the enum.</summary>
    public static string InList<T>(string column)
        where T : struct, Enum =>
        $"{column} in ({string.Join(", ", Enum.GetValues<T>().Select(value => $"'{ToCode(value)}'"))})";
}

/// <summary>Stores an enum as snake_case text; never the number.</summary>
internal sealed class SnakeCaseEnumConverter<T>()
    : ValueConverter<T, string>(value => SnakeCaseEnum.ToCode(value), code => ValueByCode[code])
    where T : struct, Enum
{
    private static readonly Dictionary<string, T> ValueByCode = Enum.GetValues<T>().ToDictionary(SnakeCaseEnum.ToCode, StringComparer.Ordinal);
}
