using System.Globalization;
using System.Text.RegularExpressions;

namespace PizzaAgent.Api.Agent;

/// <summary>Detects replies that tell the customer something was done when no function did it.</summary>
internal static partial class ClaimCheck
{
    /// <param name="reply">Text of the model.</param>
    /// <param name="somethingChanged">Whether any function succeeded while answering this message.</param>
    /// <param name="cancelled">Whether an order or draft was cancelled, now or before.</param>
    /// <param name="confirmed">Whether the conversation has an order and no draft in progress.</param>
    public static bool IsFalse(string reply, bool somethingChanged, bool cancelled, bool confirmed) =>
        (!somethingChanged && Added().IsMatch(reply))
        || (!cancelled && Cancelled().IsMatch(reply))
        || (!confirmed && Confirmed().IsMatch(reply));

    /// <summary>Whether the reply has an amount of money that is not in what the model was told.</summary>
    public static bool InventsAmount(string reply, string known)
    {
        HashSet<int> real = [.. Amounts(known)];
        return Amounts(reply).Any(amount => !real.Contains(amount));
    }

    /// <summary>Whether the reply gives a progress of the order that is not its real status.</summary>
    public static bool InventsProgress(string reply, string known) =>
        Progress().Matches(reply).Any(match => !known.Contains(match.Value, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex(@"\b(en camino|en preparación)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Progress();

    /// <summary>Whether the reply already tells the customer that the location is not covered.</summary>
    public static bool SaysNotCovered(string reply) => NotCovered().IsMatch(reply);

    [GeneratedRegex(@"\b(no (llegamos|entregamos|tenemos cobertura|hay cobertura)|(fuera de|sin) (nuestra |la )?(zona|cobertura|área))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotCovered();

    private static IEnumerable<int> Amounts(string text) =>
        Amount().Matches(text)
            .Select(match => int.TryParse(string.Concat(match.Value.Where(char.IsAsciiDigit)), NumberStyles.None, CultureInfo.InvariantCulture, out int amount) ? amount : -1);

    /// <summary>"$53.000", "53,000" or "53000": prices have four digits or more. Longer runs are phones.</summary>
    [GeneratedRegex(@"(?<![\d.,]|\d )(\d{1,3}([.,]\d{3})+|\d{4,6})(?![\d])", RegexOptions.CultureInvariant)]
    private static partial Regex Amount();

    [GeneratedRegex(@"(?<!\bno )\b(agregué|añadí|actualicé|cambié|quité|(he|hemos|ha sido|está|quedó) (agregado|añadido|actualizado|cambiado|modificado|quitado))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Added();

    [GeneratedRegex(@"(?<!\bno )\b(confirmé|(he|has|hemos|está|quedó|queda|ha sido) confirmado|pedido confirmado|(?<!\b(así|luego|después|entonces) )confirmamos (tu|el) pedido|(vamos a|estamos) prepar(ar|ando))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Confirmed();

    [GeneratedRegex(@"(?<!\bno )\b(cancelé|(he|hemos|está|quedó|queda|ha sido) cancelado|pedido cancelado)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Cancelled();
}
