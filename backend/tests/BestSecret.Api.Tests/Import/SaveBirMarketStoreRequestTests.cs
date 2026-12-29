using BestSecret.Api.Features.Import.BirMarket;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BestSecret.Api.Tests.Import;

public sealed class SaveBirMarketStoreRequestTests
{
    [Fact]
    public void Mvc_validation_accepts_valid_store_request()
    {
        var services = new ServiceCollection();
        services.AddLogging().AddControllers();
        using var provider = services.BuildServiceProvider();
        var context = new ActionContext(new DefaultHttpContext { RequestServices = provider }, new RouteData(), new ActionDescriptor());

        provider.GetRequiredService<IObjectModelValidator>().Validate(context, null, string.Empty,
            new SaveBirMarketStoreRequest("New shop", "https://birmarket.az/merchant/99999-new-shop"));

        Assert.True(context.ModelState.IsValid);
    }

    [Theory]
    [InlineData("", "https://birmarket.az/merchant/99999-new-shop")]
    [InlineData("New shop", "")]
    public void Mvc_validation_rejects_empty_required_fields(string name, string url)
    {
        var services = new ServiceCollection();
        services.AddLogging().AddControllers();
        using var provider = services.BuildServiceProvider();
        var context = new ActionContext(new DefaultHttpContext { RequestServices = provider }, new RouteData(), new ActionDescriptor());

        provider.GetRequiredService<IObjectModelValidator>().Validate(context, null, string.Empty,
            new SaveBirMarketStoreRequest(name, url));

        Assert.False(context.ModelState.IsValid);
    }
}
