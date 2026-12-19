using FluentValidation;
using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Infrastructure.Http;

internal static class ValidationRules
{
    public static IRuleBuilderOptions<T, double?> Latitude<T>(this IRuleBuilder<T, double?> rule) =>
        rule.NotNull().InclusiveBetween(-90, 90);

    public static IRuleBuilderOptions<T, double?> Longitude<T>(this IRuleBuilder<T, double?> rule) =>
        rule.NotNull().InclusiveBetween(-180, 180);

    public static IRuleBuilderOptions<T, IReadOnlyList<TItem>?> OrderLines<T, TItem>(this IRuleBuilder<T, IReadOnlyList<TItem>?> rule) =>
        rule.NotEmpty().WithMessage("At least one item is required.")
            .Must(items => items is null || items.Count <= OrderPricing.MaxLines).WithMessage($"At most {OrderPricing.MaxLines} items are allowed.");

    /// <summary>Rejects control characters: PostgreSQL does not store the null one.</summary>
    public static IRuleBuilderOptions<T, string?> PlainText<T>(this IRuleBuilder<T, string?> rule, int maximumLength) =>
        rule.MaximumLength(maximumLength)
            .Must(text => text is null || !text.Any(char.IsControl)).WithMessage("'{PropertyName}' must not contain control characters.");
}
