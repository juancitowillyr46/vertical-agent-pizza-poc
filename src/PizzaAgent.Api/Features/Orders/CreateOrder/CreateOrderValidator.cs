using FluentValidation;
using PizzaAgent.Api.Domain;
using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Orders.CreateOrder;

public sealed class CreateOrderValidator : AbstractValidator<CreateOrderRequest>
{
    public CreateOrderValidator()
    {
        RuleFor(x => x.Items).OrderLines();
        RuleForEach(x => x.Items).NotNull().ChildRules(item =>
        {
            item.RuleFor(x => x.OptionId).NotEmpty();
            item.RuleFor(x => x.Quantity).InclusiveBetween(1, OrderPricing.MaxQuantity);
            item.RuleFor(x => x.Notes).PlainText(200);
        });
        RuleFor(x => x.Customer).NotNull().ChildRules(customer =>
        {
            customer.RuleFor(x => x!.Name).NotEmpty().PlainText(100);
            customer.RuleFor(x => x!.Phone).NotEmpty().Matches(@"^\+?[0-9]{7,15}\z").WithMessage("Phone number is not valid. Use 7 to 15 digits, optionally starting with '+'.");
        });
        RuleFor(x => x.Address).NotEmpty().PlainText(200);
        RuleFor(x => x.Location).NotNull().ChildRules(location =>
        {
            location.RuleFor(x => x!.Latitude).Latitude();
            location.RuleFor(x => x!.Longitude).Longitude();
        });
    }
}
