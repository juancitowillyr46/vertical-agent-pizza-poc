using FluentValidation;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Orders.CalculateTotal;

public sealed class CalculateTotalValidator : AbstractValidator<CalculateTotalRequest>
{
    public CalculateTotalValidator()
    {
        RuleFor(x => x.Items).OrderLines();
        RuleForEach(x => x.Items).NotNull().ChildRules(item =>
        {
            item.RuleFor(x => x.OptionId).NotEmpty();
            item.RuleFor(x => x.Quantity).InclusiveBetween(1, OrderPricing.MaxQuantity);
            item.RuleFor(x => x.Notes).PlainText(200);
        });
    }
}
