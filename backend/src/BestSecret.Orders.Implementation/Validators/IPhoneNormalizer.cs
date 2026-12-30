namespace BestSecret.Orders.Implementation.Validators;

internal interface IPhoneNormalizer
{
    /// <summary>Returns "+" and digits, or null when the text is not a phone number.</summary>
    string? Normalize(string value);
}
