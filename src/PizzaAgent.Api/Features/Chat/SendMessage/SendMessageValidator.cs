using FluentValidation;
using PizzaAgent.Api.Infrastructure.Http;

namespace PizzaAgent.Api.Features.Chat.SendMessage;

public sealed class SendMessageValidator : AbstractValidator<SendMessageRequest>
{
    public SendMessageValidator()
    {
        RuleFor(x => x.Message).NotEmpty().MaximumLength(1000)
            .Must(text => text is null || !text.Contains('\0', StringComparison.Ordinal)).WithMessage("'Message' must not contain null characters.");
        RuleFor(x => x.Location!).ChildRules(location =>
        {
            location.RuleFor(x => x.Latitude).Latitude();
            location.RuleFor(x => x.Longitude).Longitude();
        }).When(x => x.Location is not null);
    }
}
