using System.Collections.Immutable;
using BestSecret.Orders.Commands;
using BestSecret.Orders.Exceptions;
using BestSecret.Orders.Implementation.Commands.Rows;
using BestSecret.Orders.Implementation.Validators;
using BestSecret.Orders.Models;
using BestSecret.Products.Models;
using BestSecret.Products.Queries;
using BestSecret.Settings.Queries;
using BestSecret.Sql.Transactions;

namespace BestSecret.Orders.Implementation.Commands;

internal sealed class CreateOrderCommand(
    IOrderValidator validator,
    IValidateCartQuery validateCart,
    IGetStoreSettingsQuery getSettings,
    IBestSecretTransactionFactory transactions) : ICreateOrderCommand
{
    private const string DefaultCurrency = "AZN";

    private const string ExistingSql = """
        SELECT o.id AS "Id", o.number AS "Number", o.status AS "Status", o.phone AS "Phone", o.total AS "Total"
        FROM orders o
        WHERE o.client_key = @ClientKey
        FOR UPDATE
        """;

    private const string ExistingLinesSql = """
        SELECT l.variant_id AS "VariantId", l.quantity AS "Quantity"
        FROM order_lines l
        WHERE l.order_id = @Id
        """;

    private const string InsertSql = """
        INSERT INTO orders (id, client_key, phone, language, currency_code, subtotal, savings, total)
        VALUES (@Id, @ClientKey, @Phone, @Language, @CurrencyCode, @Subtotal, @Savings, @Total)
        ON CONFLICT (client_key) DO NOTHING
        RETURNING number
        """;

    private const string InsertLineSql = """
        INSERT INTO order_lines (order_id, position, variant_id, brand, name_az, name_en, slug_az, slug_en, volume,
            color_az, color_en, color_code, price, sale_price, discount_percent, quantity, line_total)
        VALUES (@OrderId, @Position, @VariantId, @Brand, @NameAz, @NameEn, @SlugAz, @SlugEn, @Volume,
            @ColorAz, @ColorEn, @ColorCode, @Price, @SalePrice, @DiscountPercent, @Quantity, @LineTotal)
        """;

    private const string SetPhoneSql = """
        UPDATE orders
        SET phone = @Phone,
            alert_requested_at = now(),
            telegram_sent_at = NULL,
            telegram_attempts = 0,
            telegram_next_attempt_at = now()
        WHERE id = @Id
        """;

    public async Task<OrderReceiptModel> ExecuteAsync(CreateOrderModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        var order = validator.Validate(model);

        // Prices come from the catalog, never from the browser.
        var cart = await validateCart.QueryAsync(order.Lines);
        var lines = cart.Lines.Where(line => line.Status == CartLineStatus.Ok).ToImmutableList();
        if (lines.Count == 0) throw new OrderConflictException("None of the products are available.");
        if (cart.Total != order.ExpectedTotal) throw new OrderConflictException("The total has changed.");
        var currency = (await getSettings.QueryAsync())?.CurrencyCode ?? DefaultCurrency;

        await using var transaction = await transactions.BeginAsync();
        var receipt = await FindAsync(transaction, order, cart.Total, lines)
            ?? await InsertAsync(transaction, order, cart, lines, currency)
            // Another request with the same key was saved between the two statements.
            ?? await FindAsync(transaction, order, cart.Total, lines)
            ?? throw new InvalidOperationException("The order was neither inserted nor found.");
        await transaction.CommitAsync();

        return receipt;
    }

    private async Task<OrderReceiptModel?> FindAsync(
        IBestSecretTransaction transaction, CreateOrderModel order, decimal total, ImmutableList<CartLineResultModel> lines)
    {
        var existing = await transaction.QuerySingleOrDefaultAsync<ExistingOrderRow>(ExistingSql, new { order.ClientKey });
        if (existing is null) return null;

        var saved = await transaction.QueryAsync<ExistingOrderLineRow>(ExistingLinesSql, new { existing.Id });
        var same = existing.Status == "new" && existing.Total == total && saved.Count == lines.Count
            && saved.ToHashSet().SetEquals(lines.Select(line => new ExistingOrderLineRow(line.VariantId, line.Quantity)));
        if (!same) throw new OrderConflictException("The key belongs to another order.");

        if (order.Phone is null || order.Phone == existing.Phone) return new OrderReceiptModel(existing.Number, false);

        await transaction.ExecuteAsync(SetPhoneSql, new { existing.Id, order.Phone });

        return new OrderReceiptModel(existing.Number, true);
    }

    private async Task<OrderReceiptModel?> InsertAsync(
        IBestSecretTransaction transaction,
        CreateOrderModel order,
        CartValidationModel cart,
        ImmutableList<CartLineResultModel> lines,
        string currency)
    {
        var id = Guid.CreateVersion7();
        var number = await transaction.QuerySingleOrDefaultAsync<long?>(InsertSql, new
        {
            Id = id,
            order.ClientKey,
            order.Phone,
            order.Language,
            CurrencyCode = currency,
            cart.Subtotal,
            cart.Savings,
            cart.Total,
        });
        if (number is null) return null;

        await transaction.ExecuteAsync(InsertLineSql, lines.Select((line, index) => new
        {
            OrderId = id,
            Position = index,
            line.VariantId,
            line.Brand,
            line.NameAz,
            line.NameEn,
            line.SlugAz,
            line.SlugEn,
            line.Volume,
            line.ColorAz,
            line.ColorEn,
            line.ColorCode,
            line.Price,
            line.SalePrice,
            line.DiscountPercent,
            line.Quantity,
            line.LineTotal,
        }).ToList());

        return new OrderReceiptModel(number.Value, true);
    }
}
