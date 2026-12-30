namespace BestSecret.Products.Models;

/// <summary>Where an imported product is sold on BirMarket.</summary>
/// <param name="Stores">Our store names that list it, or null when no store link is left.</param>
/// <param name="Variant">Volume and colour of the variant it fills, when known.</param>
public sealed record ProductSourceLinkModel(string Url, string? Stores, string? Variant, bool IsPresent);
