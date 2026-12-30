using System.Collections.Immutable;
using System.ComponentModel.DataAnnotations;
using BestSecret.Api.Features.Cart.Requests;
using BestSecret.Orders.Models;
using BestSecret.Products.Models;

namespace BestSecret.Api.Features.Orders.Requests;

public sealed record CreateOrderRequest : IValidatableObject
{
    public Guid ClientKey { get; init; }

    [Required]
    [MinLength(1)]
    [MaxLength(100)]
    public List<ValidateCartLineRequest>? Lines { get; init; }

    [MaxLength(40)]
    public string? Phone { get; init; }

    [Required]
    public string? Language { get; init; }

    public decimal ExpectedTotal { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Lines is not null && Lines.Contains(null!))
        {
            yield return new ValidationResult("Order lines must not be null.", ["lines"]);
        }
    }

    public CreateOrderModel ToModel() => new(
        ClientKey,
        (Lines ?? []).Select(l => new CartLineModel(l.VariantId, l.Quantity)).ToImmutableList(),
        Phone,
        Language ?? string.Empty,
        ExpectedTotal);
}
