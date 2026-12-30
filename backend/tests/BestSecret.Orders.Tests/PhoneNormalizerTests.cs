using BestSecret.Orders.Implementation.Validators;

namespace BestSecret.Orders.Tests;

public sealed class PhoneNormalizerTests
{
    [Theory]
    [InlineData("0501234567")]
    [InlineData("501234567")]
    [InlineData("050 123 45 67")]
    [InlineData("(050) 123-45-67")]
    [InlineData("994501234567")]
    [InlineData("+994501234567")]
    [InlineData("+994 50 123 45 67")]
    public void Azerbaijani_numbers_get_the_country_code(string value) =>
        Assert.Equal("+994501234567", new PhoneNormalizer().Normalize(value));

    [Theory]
    [InlineData("+44 20 7946 0958", "+442079460958")]
    [InlineData("+90 532 123 45 67", "+905321234567")]
    public void International_numbers_are_kept(string value, string expected) =>
        Assert.Equal(expected, new PhoneNormalizer().Normalize(value));

    [Theory]
    [InlineData("")]
    [InlineData("+")]
    [InlineData("123")]
    [InlineData("050123456")]
    [InlineData("05012345678")]
    [InlineData("+99450123456")]
    [InlineData("+9940501234567")]
    [InlineData("+0123456789")]
    [InlineData("+1234567890123456")]
    [InlineData("050 abc 45 67")]
    [InlineData("050+1234567")]
    public void Anything_else_is_rejected(string value) => Assert.Null(new PhoneNormalizer().Normalize(value));
}
