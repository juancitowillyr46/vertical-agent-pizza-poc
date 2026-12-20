using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace PizzaAgent.Api.Infrastructure.Database;

internal static class SnakeCaseEnum
{
    public static string ToCode<T>(T value)
        where T : struct, Enum =>
        JsonNamingPolicy.SnakeCaseLower.ConvertName(value.ToString());

    public static string InList<T>(string column)
        where T : struct, Enum =>
        $"{column} in ({string.Join(", ", Enum.GetValues<T>().Select(value => $"'{ToCode(value)}'"))})";
}

internal sealed class SnakeCaseEnumConverter<T>()
    : ValueConverter<T, string>(value => SnakeCaseEnum.ToCode(value), code => ValueByCode[code])
    where T : struct, Enum
{
    private static readonly Dictionary<string, T> ValueByCode = Enum.GetValues<T>().ToDictionary(SnakeCaseEnum.ToCode, StringComparer.Ordinal);
}
