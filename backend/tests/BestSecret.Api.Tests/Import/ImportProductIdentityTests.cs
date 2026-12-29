using BestSecret.Api.Features.Import;

namespace BestSecret.Api.Tests.Import;

public sealed class ImportProductIdentityTests
{
    private readonly ImportProductIdentity _identity = new();

    [Theory]
    [InlineData("Lattafa Perfumes", "Lattafa Perfumes Khamrah uniseks ətir suyu 100 ml", "Lattafa", "Khamrah Eau de Parfum")]
    [InlineData("Maison Alhambra", "Alhambra Delilah qadınlar üçün ətir suyu 100 ml", "Alhambra", "Delilah")]
    [InlineData("Dior", "Dior Sauvage kişilər üçün ətir suyu 100 ml", "Dior", "Sauvage EDP")]
    public void Equivalent_brand_and_model_have_the_same_key(string brand1, string name1, string brand2, string name2)
    {
        Assert.Equal(_identity.Keys(brand1, name1, ""), _identity.Keys(brand2, "", name2));
    }

    [Theory]
    [InlineData("Khamrah", "Khamrah Qahwa")]
    [InlineData("Asad", "Asad Zanzibar")]
    [InlineData("Sauvage EDP", "Sauvage EDT")]
    [InlineData("Foundation 30", "Foundation 40")]
    public void Different_models_or_explicit_shades_remain_distinct(string first, string second)
    {
        Assert.NotEqual(_identity.Keys("Brand", first, ""), _identity.Keys("Brand", second, ""));
    }
}
