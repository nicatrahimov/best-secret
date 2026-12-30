namespace BestSecret.Orders.Implementation.Validators;

/// <summary>Accepts Azerbaijani numbers with or without the country code, and international numbers that start with "+".</summary>
internal sealed class PhoneNormalizer : IPhoneNormalizer
{
    private const string Separators = " -().\u00A0";
    private const string CountryCode = "994";
    private const int LocalLength = 9;

    public string? Normalize(string value)
    {
        var text = string.Concat(value.Where(c => !Separators.Contains(c)));
        var international = text.StartsWith('+');
        var digits = international ? text[1..] : text;
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit)) return null;

        if (digits.StartsWith(CountryCode, StringComparison.Ordinal) && (international || digits.Length == CountryCode.Length + LocalLength))
        {
            return Local(digits[CountryCode.Length..]);
        }

        if (international) return digits.Length is >= 8 and <= 15 && digits[0] != '0' ? "+" + digits : null;

        return Local(digits[0] == '0' ? digits[1..] : digits);
    }

    private string? Local(string digits) =>
        digits.Length == LocalLength && digits[0] != '0' ? "+" + CountryCode + digits : null;
}
