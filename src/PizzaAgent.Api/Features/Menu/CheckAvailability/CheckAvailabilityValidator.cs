using FluentValidation;
using PizzaAgent.Api.Domain;

namespace PizzaAgent.Api.Features.Menu.CheckAvailability;

public sealed class CheckAvailabilityValidator : AbstractValidator<CheckAvailabilityRequest>
{
    public CheckAvailabilityValidator() => RuleFor(x => x.Quantity).InclusiveBetween(1, OrderPricing.MaxQuantity);
}
