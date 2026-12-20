using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Features.Menu.GetMenu;

namespace PizzaAgent.Api.Agent;

public sealed record MenuMatch(Guid OptionId, string Name, bool Available);

/// <summary>Line of the order that the customer is changing for another one.</summary>
public sealed record MenuSwap(DraftItem Item, string Name, bool IsSameProduct);

/// <summary>The menu as the model reads it, and the way back from what the model wrote to a menu option.</summary>
public sealed partial class MenuCatalog(IReadOnlyList<MenuItemResponse> items)
{
    /// <summary>Spanish name of the products whose English name a customer would not use.</summary>
    private static readonly Dictionary<string, string> SpanishNames = new(StringComparer.Ordinal)
    {
        ["Caesar Salad"] = "ensalada césar",
        ["Garlic Bread"] = "pan de ajo",
        ["BBQ Chicken Pizza"] = "pollo BBQ",
        ["Four Cheese Pizza"] = "cuatro quesos",
        ["Margherita Pizza"] = "margarita",
        ["Veggie Pizza"] = "vegetariana",
        ["Cola"] = "gaseosa",
        ["Lemonade"] = "limonada",
        ["Water"] = "agua",
        ["Extra Cheese"] = "queso extra",
        ["Extra Mushrooms"] = "champiñones extra",
        ["Family Combo"] = "combo familiar",
    };

    private static readonly Dictionary<string, string> SizeWords = new(StringComparer.Ordinal)
    {
        ["grande"] = "large",
        ["grand"] = "large", // "grandes", as Spanish.Words returns it
        ["mediana"] = "medium",
        ["mediano"] = "medium",
        ["litro"] = "l",
    };

    private static readonly HashSet<string> Units = new(StringComparer.Ordinal) { "ml", "l" };

    private static readonly HashSet<string> FillerWords = new(StringComparer.Ordinal) { "pizza", "de", "del", "con", "la", "el", "un", "una", "y" };

    /// <summary>Words shared by several products: saying them does not name one.</summary>
    private static readonly HashSet<string> GenericWords = new(FillerWords, StringComparer.Ordinal) { "extra", "combo" };

    public string ToPrompt()
    {
        var menu = new StringBuilder();
        foreach (MenuItemResponse item in items)
        {
            menu.Append(item.Name);
            if (SpanishNames.TryGetValue(item.Name, out string? spanish))
            {
                menu.Append(CultureInfo.InvariantCulture, $" ({spanish})");
            }

            menu.Append(": ").AppendJoin(", ", item.Options.Select(option =>
                $"{option.Label} {(option.Available ? option.Price.ToString(CultureInfo.InvariantCulture) : "AGOTADO")}"));
            if (item.Includes is { Count: > 0 } includes)
            {
                menu.Append(". Trae ").AppendJoin(", ", includes.Select(component => $"{component.Quantity} {component.Name}"));
            }

            menu.Append('\n');
        }

        return menu.ToString().TrimEnd();
    }

    /// <param name="product">Product as the model wrote it.</param>
    /// <param name="size">Size as the model wrote it, if any.</param>
    /// <param name="draft">A product without size means the one already in the order.</param>
    /// <param name="conversation">What was said. A product nobody mentioned is a substitution made by the model.</param>
    public Result<MenuMatch> Find(string product, string? size, OrderDraft draft, string conversation)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(conversation);
        List<MenuItemResponse> matches = ProductsNamed(product);
        if (matches.Count == 0)
        {
            return AgentErrors.Tool("product_not_found", "Product not found", $"'{product}' no está en el menú. Díselo al cliente y ofrécele: {Names(items)}.");
        }

        if (matches.Count > 1)
        {
            return AgentErrors.Tool("product_ambiguous", "Product ambiguous", $"'{product}' puede ser: {Names(matches)}. Pregunta cuál quiere.");
        }

        MenuItemResponse item = matches[0];
        MenuOptionResponse[] inDraft = [.. item.Options.Where(option => draft.Items.Any(line => line.OptionId == option.Id))];
        if (inDraft.Length == 0 && !IsMentioned(item, conversation))
        {
            return AgentErrors.Tool(
                "product_not_requested",
                "Product not requested",
                $"El cliente no mencionó {item.Name}. Si pidió algo que no está en el menú, díselo y ofrécele: {Names(items)}. Si no, pregúntale si quiere {item.Name}.");
        }

        MenuOptionResponse? chosen = item.Options.Count == 1
            ? item.Options[0]
            : SizeWithin(item, size ?? product) ?? (size is null && inDraft.Length == 1 ? inDraft[0] : null);
        return chosen is null
            ? SizeRequired(item)
            : new MenuMatch(chosen.Id, $"{item.Name} - {chosen.Label}", chosen.Available);
    }

    /// <summary>Whether a message names any product.</summary>
    public bool IsAnyMentioned(string message) => items.Any(item => IsMentioned(item, message));

    /// <summary>Whether a message says a size of any product that has several.</summary>
    public bool IsAnySizeSaid(string message) =>
        items.Where(item => item.Options.Count > 1).SelectMany(item => item.Options).Any(option => IsSizeSaid(option.Label, message));

    /// <summary>
    /// Error if the size of a new line was chosen by the model. The customer has to say it, or accept the only one
    /// the agent offered.
    /// </summary>
    public Error? FindUnsaidSize(Guid optionId, OrderDraft draft, string customerSaid, string? lastReply)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(customerSaid);
        if (ItemOf(optionId) is not { Options.Count: > 1 } item || draft.Items.Any(line => line.OptionId == optionId))
        {
            return null;
        }

        Guid[] offered = [.. item.Options.Where(option => lastReply is not null && IsSizeSaid(option.Label, lastReply)).Select(option => option.Id)];
        return IsSizeSaid(LabelOf(item, optionId), customerSaid) || (offered.Length == 1 && offered[0] == optionId) ? null : SizeRequired(item);
    }

    /// <summary>Line that a new option takes the place of, if the message swaps products or corrects the size. Null if it is unclear.</summary>
    public MenuSwap? FindSwapped(Guid newOptionId, OrderDraft draft, string message)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(message);
        if (ItemOf(newOptionId) is not { } newItem || draft.Items.Any(line => line.OptionId == newOptionId))
        {
            return null;
        }

        (DraftItem Line, MenuItemResponse Item)[] lines =
            [.. draft.Items.Select(line => (line, ItemOf(line.OptionId))).Where(pair => pair.Item2 is not null).Select(pair => (pair.line, pair.Item2!))];
        if (Spanish.SwappedOut(message) is { } outgoing)
        {
            (DraftItem Line, MenuItemResponse Item)[] named = [.. lines.Where(pair => IsMentioned(pair.Item, outgoing))];
            if (named.Length > 1)
            {
                named = [.. named.Where(pair => IsSizeSaid(LabelOf(pair.Item, pair.Line.OptionId), outgoing))];
            }

            if (named.Length == 1)
            {
                return ToSwap(named[0]);
            }
        }

        (DraftItem Line, MenuItemResponse Item)[] otherSizes = [.. lines.Where(pair => pair.Item == newItem)];
        return otherSizes.Length == 1 && Spanish.CorrectsChoice(message) ? ToSwap(otherSizes[0]) : null;

        MenuSwap ToSwap((DraftItem Line, MenuItemResponse Item) pair) =>
            new(pair.Line, $"{pair.Item.Name} - {LabelOf(pair.Item, pair.Line.OptionId)}", pair.Item == newItem);
    }

    private MenuItemResponse? ItemOf(Guid optionId) => items.FirstOrDefault(item => item.Options.Any(option => option.Id == optionId));

    private static string LabelOf(MenuItemResponse item, Guid optionId) => item.Options.First(option => option.Id == optionId).Label;

    private static Error SizeRequired(MenuItemResponse item) =>
        AgentErrors.Tool("size_required", "Size required", $"{item.Name} viene en: {string.Join(", ", item.Options.Select(option => option.Label))}. Pregunta cuál quiere.");

    /// <summary>Whether a text says a size, with or without its unit: "400", "400ml" or "litro y medio".</summary>
    private static bool IsSizeSaid(string label, string text) =>
        SizeWordsOf(text).Contains(SizeWordsOf(label), StringComparison.Ordinal);

    private static string SizeWordsOf(string text) =>
        $" {string.Join(' ', Spanish.Words(UnitStart().Replace(text.Replace("litro y medio", "1.5 l", StringComparison.OrdinalIgnoreCase), " ")).Select(ToLabelWord).Where(word => !Units.Contains(word)))} ";

    [GeneratedRegex(@"(?<=\d)(?=\p{L})", RegexOptions.CultureInvariant)]
    private static partial Regex UnitStart();

    private List<MenuItemResponse> ProductsNamed(string product)
    {
        HashSet<string> asked = [.. Spanish.Words(product).Select(ToLabelWord)];
        asked.ExceptWith(FillerWords);
        asked.ExceptWith(items.SelectMany(item => item.Options).SelectMany(option => Spanish.Words(option.Label)));
        if (asked.Count == 0)
        {
            return [];
        }

        List<MenuItemResponse> exact = [.. items.Where(item => NamesOf(item).Any(asked.SetEquals))];
        return exact.Count > 0 ? exact : [.. items.Where(item => NamesOf(item).Any(asked.IsSubsetOf))];
    }

    private static IEnumerable<HashSet<string>> NamesOf(MenuItemResponse item)
    {
        yield return NameWords(item.Name);
        if (SpanishNames.TryGetValue(item.Name, out string? spanish))
        {
            yield return NameWords(spanish);
        }
    }

    private static HashSet<string> NameWords(string name)
    {
        HashSet<string> words = [.. Spanish.Words(name)];
        words.ExceptWith(FillerWords);
        return words;
    }

    private static bool IsMentioned(MenuItemResponse item, string conversation)
    {
        string[] said = Spanish.Words(conversation);
        return NamesOf(item).SelectMany(words => words).Where(word => !GenericWords.Contains(word))
            .Any(word => said.Any(other => Spanish.IsSimilar(word, other)));
    }

    private static MenuOptionResponse? SizeWithin(MenuItemResponse item, string text)
    {
        string asked = SizeKey(text);
        MenuOptionResponse[] matches =
        [
            .. item.Options.Where(option => SizeKey(option.Label) is var label
                && (asked.Contains(label, StringComparison.Ordinal) || (asked.Length > 0 && label.StartsWith(asked, StringComparison.Ordinal)))),
        ];
        return matches.Length == 1 ? matches[0] : null;
    }

    /// <summary>"1.5 litros", "1,5 L" and "litro y medio" are the same size.</summary>
    private static string SizeKey(string text) =>
        string.Concat(Spanish.Words(text.Replace("litro y medio", "1.5 l", StringComparison.OrdinalIgnoreCase)).Select(ToLabelWord));

    private static string ToLabelWord(string word) => SizeWords.GetValueOrDefault(word, word);

    private static string Names(IEnumerable<MenuItemResponse> products) => string.Join(", ", products.Select(product => product.Name));
}
