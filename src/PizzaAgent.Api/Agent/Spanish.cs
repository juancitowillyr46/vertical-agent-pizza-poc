using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Agent;

/// <summary>How the agent writes and compares the Spanish of the customer.</summary>
internal static partial class Spanish
{
    private static readonly NumberFormatInfo Pesos = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = ",", NumberDecimalDigits = 0 };

    /// <summary>Words that accept the order, written as <see cref="Words"/> returns them.</summary>
    private static readonly HashSet<string> YesWords = new(StringComparer.Ordinal) { "si", "confirmo", "confirmar", "confirmalo", "confirmado", "dale", "ok", "correcto" };

    /// <summary>Words that can go with a yes without changing it.</summary>
    private static readonly HashSet<string> NeutralWords = new(StringComparer.Ordinal)
    {
        "lo", "el", "mi", "pedido", "por", "favor", "gracia", "todo", "esta", "bien", "perfecto", "listo", "claro",
    };

    public static string Money(int amount) => "$" + amount.ToString("N", Pesos);

    public static string Status(OrderStatus status) => status switch
    {
        OrderStatus.Draft => "sin confirmar",
        OrderStatus.Confirmed => "confirmado",
        OrderStatus.Preparing => "en preparación",
        OrderStatus.OnTheWay => "en camino",
        OrderStatus.Delivered => "entregado",
        OrderStatus.Cancelled => "cancelado",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    /// <summary>Whether the whole message is a yes. "Sí, pero..." or a question is not: the model has to read those.</summary>
    public static bool IsPlainYes(string message)
    {
        string[] words = Words(message);
        return !message.Contains('?', StringComparison.Ordinal)
            && words.Any(YesWords.Contains)
            && words.All(word => YesWords.Contains(word) || NeutralWords.Contains(word));
    }

    /// <summary>Whether the customer asks how the order is going.</summary>
    public static bool AsksForStatus(string message) => StatusQuestion().IsMatch(message);

    [GeneratedRegex(@"\b(c[oó]mo va|en qu[eé] va|estado del? (mi )?pedido|ya viene|ya sali[oó]|d[oó]nde (est[aá]|viene|va) mi (pedido|pizza))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StatusQuestion();

    /// <summary>Lowercase words without accents or plural endings.</summary>
    public static string[] Words(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (char c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                plain.Append(char.IsLetterOrDigit(c) ? c : ' ');
            }
        }

        return [.. plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Singular)];
    }

    /// <summary>Same word, allowing the typos of a chat in long ones ("peperoni"). With two typos, "cuanto" would be "cuatro".</summary>
    public static bool IsSimilar(string a, string b) =>
        a == b || Math.Min(a.Length, b.Length) switch
        {
            >= 8 => Distance(a, b) <= 2,
            >= 6 => Distance(a, b) <= 1,
            _ => false,
        };

    private static string Singular(string word) =>
        word.Length > 5 && word.EndsWith("es", StringComparison.Ordinal) ? word[..^2]
        : word.Length > 3 && word.EndsWith('s') ? word[..^1]
        : word;

    private static int Distance(string a, string b)
    {
        int[] previous = [.. Enumerable.Range(0, b.Length + 1)];
        for (int i = 1; i <= a.Length; i++)
        {
            int[] current = new int[b.Length + 1];
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int replaced = previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1);
                current[j] = Math.Min(replaced, Math.Min(previous[j], current[j - 1]) + 1);
            }

            previous = current;
        }

        return previous[b.Length];
    }
}
