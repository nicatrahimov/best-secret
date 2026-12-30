namespace BestSecret.Orders.Models;

/// <param name="AlertRequested">False when the request repeated an order without adding anything new.</param>
public sealed record OrderReceiptModel(long Number, bool AlertRequested);
