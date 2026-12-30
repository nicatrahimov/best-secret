using BestSecret.Orders.Exceptions;
using BestSecret.Orders.Models;

namespace BestSecret.Orders.Implementation.Validators;

internal sealed class OrderValidator(IPhoneNormalizer phones) : IOrderValidator
{
    public CreateOrderModel Validate(CreateOrderModel model)
    {
        var errors = new Dictionary<string, string[]>();
        if (model.ClientKey == Guid.Empty) errors["clientKey"] = ["A client key is required."];
        if (model.Lines.Count == 0) errors["lines"] = ["The order has no lines."];
        if (model.Language is not ("az" or "en")) errors["language"] = ["The language must be az or en."];

        var phone = string.IsNullOrWhiteSpace(model.Phone) ? null : phones.Normalize(model.Phone);
        if (phone is null && !string.IsNullOrWhiteSpace(model.Phone)) errors["phone"] = ["The phone number is not valid."];

        return errors.Count == 0 ? model with { Phone = phone } : throw new OrderValidationException(errors);
    }
}
