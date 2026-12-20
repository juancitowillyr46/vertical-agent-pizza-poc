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

    /// <summary>Words that cancel the order, written as <see cref="Words"/> returns them.</summary>
    private static readonly HashSet<string> CancelWords = new(StringComparer.Ordinal)
    {
        "cancela", "cancelar", "cancelalo", "cancele", "cancelo", "anula", "anular", "anulalo",
    };

    /// <summary>Words that can go with a cancellation without changing it.</summary>
    private static readonly HashSet<string> CancelNeutralWords = new(StringComparer.Ordinal)
    {
        "lo", "el", "mi", "pedido", "por", "favor", "gracia", "todo", "quiero", "mejor", "ya", "entonce",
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

    /// <summary>
    /// Whether the whole message cancels the order. "Cancela la cola", "no canceles" or a question is not: the model has to read those.
    /// </summary>
    public static bool IsPlainCancel(string message)
    {
        string[] words = Words(NothingWanted().Replace(message, " "));
        return !message.Contains('?', StringComparison.Ordinal)
            && words.Any(CancelWords.Contains)
            && words.All(word => CancelWords.Contains(word) || CancelNeutralWords.Contains(word));
    }

    [GeneratedRegex(@"\bya no quiero (nada|el pedido)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NothingWanted();

    /// <summary>What the customer wants to take out in "cambia X por Y" or "Y en vez de X". Null if nothing is swapped.</summary>
    public static string? SwappedOut(string message) =>
        Swap().Match(message) is { Success: true } swap ? swap.Groups["out"].Value : null;

    [GeneratedRegex(@"\b(c[aá]mbi\w*|reemplaz\w*|sustitu\w*)\b(?<out>.+?)\bpor\b(?! favor)|\b(en vez de|en lugar de)\b(?<out>.+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture)]
    private static partial Regex Swap();

    /// <summary>Whether the customer corrects what was ordered ("mejor grande") and adds nothing ("mejor otra grande").</summary>
    public static bool CorrectsChoice(string message) => Correction().IsMatch(message) && !Addition().IsMatch(message);

    [GeneratedRegex(@"\b(mejor|c[aá]mbi\w*|que sea|prefiero|en vez de|en lugar de)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Correction();

    [GeneratedRegex(@"\b(otr[ao]s?|tambi[eé]n|adem[aá]s|agr[eé]ga\w*|a[ñn][aá]de\w*|s[uú]ma\w*)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Addition();

    /// <summary>
    /// Whether the customer wrote a name, phone or address. With numbers only those count, because "Cra 7" can be
    /// saved as "Carrera 7"; without them, every word does.
    /// </summary>
    public static bool IsSaid(string value, string said)
    {
        string[] numbers = [.. Numbers().Matches(value).Select(match => match.Value)];
        if (numbers.Length == 0)
        {
            string[] words = Words(said);
            return Words(value).All(word => words.Any(other => IsSimilar(word, other)));
        }

        // A phone can be written in groups: "311 555 0101".
        HashSet<string> saidNumbers = [.. Numbers().Matches(said).Select(match => match.Value)];
        return numbers.All(saidNumbers.Contains)
            || (numbers is [{ Length: >= 7 } phone] && string.Concat(said.Where(char.IsAsciiDigit)).Contains(phone, StringComparison.Ordinal));
    }

    [GeneratedRegex("[0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex Numbers();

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
