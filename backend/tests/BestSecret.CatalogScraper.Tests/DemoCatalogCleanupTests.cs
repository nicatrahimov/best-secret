using System.Collections.Immutable;
using BestSecret.Api.Features.Import.Entries;
using BestSecret.Sql.Transactions;
using BestSecret.Storage;
using NSubstitute;

namespace BestSecret.CatalogScraper.Tests;

public sealed class DemoCatalogCleanupTests
{
    private readonly IBestSecretTransactionFactory _factory = Substitute.For<IBestSecretTransactionFactory>();
    private readonly IBestSecretTransaction _transaction = Substitute.For<IBestSecretTransaction>();
    private readonly IImageStore _images = Substitute.For<IImageStore>();
    private readonly Guid _demo = Guid.CreateVersion7();
    private readonly Guid _real = Guid.CreateVersion7();
    private readonly Guid _unused = Guid.CreateVersion7();
    private readonly Guid _used = Guid.CreateVersion7();
    private readonly Guid _child = Guid.CreateVersion7();

    public DemoCatalogCleanupTests()
    {
        _factory.BeginAsync().Returns(_transaction);
        _transaction.QueryAsync<DemoProductRow>(Arg.Any<string>(), Arg.Any<object?>()).Returns([new DemoProductRow(_demo, "poc:p01")]);
        _transaction.QueryAsync<DemoCategoryRow>(Arg.Any<string>(), Arg.Any<object?>()).Returns([
            new DemoCategoryRow(_unused, null, "Unused", "Unused", 1),
            new DemoCategoryRow(_used, null, "Used", "Used", 2),
            new DemoCategoryRow(_child, _used, "Child", "Child", 3),
            new DemoCategoryRow(Guid.CreateVersion7(), null, "Renamed", "Renamed", 4)
        ]);
        _transaction.QueryAsync<DemoProductCategoryRow>(Arg.Any<string>(), Arg.Any<object?>()).Returns([
            new DemoProductCategoryRow(_unused, _demo), new DemoProductCategoryRow(_child, _real)
        ]);
        _transaction.ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>()).Returns(1);
    }

    [Fact]
    public async Task Preview_keeps_real_product_categories_and_performs_no_deletion()
    {
        var report = await new DemoCatalogCleanup(_factory, _images).ExecuteAsync(Categories(), ["poc:p01"], true, CancellationToken.None);
        Assert.Equal(_demo, Assert.Single(report.Products).Id);
        Assert.Equal(_unused, Assert.Single(report.Categories).Id);
        await _transaction.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>());
        await _transaction.DidNotReceive().CommitAsync();
        await _images.DidNotReceive().DeleteFolderAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task No_demo_product_references_means_matching_empty_categories_are_preserved()
    {
        _transaction.QueryAsync<DemoProductRow>(Arg.Any<string>(), Arg.Any<object?>()).Returns([]);
        var report = await new DemoCatalogCleanup(_factory, _images).ExecuteAsync(Categories(), ["poc:p01"], false, CancellationToken.None);
        Assert.Empty(report.Categories);
        Assert.Empty(report.Products);
        await _transaction.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>());
    }

    [Fact]
    public async Task Apply_deletes_only_selected_records_then_their_image_folders()
    {
        var report = await new DemoCatalogCleanup(_factory, _images).ExecuteAsync(Categories(), ["poc:p01"], false, CancellationToken.None);
        Assert.Single(report.Products);
        Assert.Single(report.Categories);
        Assert.Empty(report.ImageCleanupErrors);
        await _transaction.Received(2).ExecuteAsync(Arg.Any<string>(), Arg.Any<object?>());
        await _transaction.Received(1).CommitAsync();
        await _images.Received(1).DeleteFolderAsync($"products/{_demo}");
        await _images.Received(1).DeleteFolderAsync($"categories/{_unused}");
        await _images.DidNotReceive().DeleteFolderAsync($"products/{_real}");
        await _images.DidNotReceive().DeleteFolderAsync($"categories/{_used}");
    }

    private ImmutableList<CategoryEntry> Categories() => [
        new("unused", null, "Unused", "Unused"), new("used", null, "Used", "Used"),
        new("child", "used", "Child", "Child"), new("renamed", null, "Original", "Original")
    ];
}
