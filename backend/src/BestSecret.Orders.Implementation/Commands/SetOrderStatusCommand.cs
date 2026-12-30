using BestSecret.Orders.Commands;
using BestSecret.Orders.Exceptions;
using BestSecret.Orders.Models;
using BestSecret.Sql.Commands;

namespace BestSecret.Orders.Implementation.Commands;

internal sealed class SetOrderStatusCommand(IBestSecretCommand command) : ISetOrderStatusCommand
{
    private const string Sql = """
        UPDATE orders
        SET status = @status,
            status_changed_at = CASE WHEN status = @status THEN status_changed_at ELSE now() END
        WHERE id = @orderId
        """;

    public async Task ExecuteAsync(Guid orderId, OrderStatus status)
    {
        if (await command.ExecuteAsync(Sql, new { orderId, status = status.ToString().ToLowerInvariant() }) == 0)
        {
            throw new OrderNotFoundException(orderId);
        }
    }
}
