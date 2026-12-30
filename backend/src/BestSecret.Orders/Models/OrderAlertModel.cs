namespace BestSecret.Orders.Models;

/// <summary>An alert that is due. <see cref="RequestedAt"/> changes when the shopper adds a phone number, which asks for a new alert.</summary>
public sealed record OrderAlertModel(Guid OrderId, DateTime RequestedAt, int Attempts);
