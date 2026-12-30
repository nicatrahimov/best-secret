using BestSecret.Orders.Models;

namespace BestSecret.Orders.Implementation.Validators;

internal interface IOrderValidator
{
    /// <summary>Returns the order with a normalized phone, or throws when a field is invalid.</summary>
    CreateOrderModel Validate(CreateOrderModel model);
}
