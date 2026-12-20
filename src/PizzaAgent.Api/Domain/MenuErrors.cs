namespace PizzaAgent.Api.Domain;

internal static class MenuErrors
{
    public static Error ProductNotFound(Guid optionId) => new(
        "product_not_found",
        "Product not found",
        $"There is no menu option with id '{optionId}'. Use an option id returned by the menu.",
        StatusCodes.Status422UnprocessableEntity);

    public static Error OptionUnavailable(SellableOption option) => new(
        "option_unavailable",
        "Option unavailable",
        $"'{option.Name}' is sold out. Offer another available option of the menu.",
        StatusCodes.Status422UnprocessableEntity);
}
