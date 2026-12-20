using FluentValidation;

namespace PizzaAgent.Api.Features.Orders.UpdateOrderStatus;

public sealed class UpdateOrderStatusValidator : AbstractValidator<UpdateOrderStatusRequest>
{
    public UpdateOrderStatusValidator() => RuleFor(x => x.Status).NotNull();
}
