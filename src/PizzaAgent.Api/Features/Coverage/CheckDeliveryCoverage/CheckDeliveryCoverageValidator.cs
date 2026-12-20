using FluentValidation;
using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Coverage.CheckDeliveryCoverage;

public sealed class CheckDeliveryCoverageValidator : AbstractValidator<CheckDeliveryCoverageRequest>
{
    public CheckDeliveryCoverageValidator() =>
        RuleFor(x => x.Location).NotNull().ChildRules(location =>
        {
            location.RuleFor(x => x!.Latitude).Latitude();
            location.RuleFor(x => x!.Longitude).Longitude();
        });
}
