# Orders: database, admin page and Telegram

Status: approved by the owner on 2026-12-30, with one change: the confirmation shown to the shopper does not repeat their phone number.

Supersedes in the [platform design](2026-12-20-best-secret-platform-design.md): the non-goal "Storing orders in the database", rule 9 of section 8, and the checkout flow and message format in section 9.

## Intent and why

Today the checkout only opens WhatsApp with a pre-filled message. If the shopper does not tap Send there, the store never learns about the order. Every order must reach the store, and the store must be able to call the shopper back when they left a number.

## Goals

1. Every submitted order is saved with a number, before WhatsApp is involved.
2. The team sees a new order in a Telegram group within seconds.
3. The owner follows orders in the admin panel and changes their status.
4. The shopper may leave a phone number. It is optional.

## Non-goals

Online payment, customer accounts, delivery address, SMS or email, WhatsApp Business API, managing orders from Telegram, reducing stock when an order arrives, sales statistics.

## Anti-goals

- A sale is lost because our API or Telegram is down.
- The store receives a price the shopper did not see.
- The bot token or a phone number ends up in the repository or in the logs.

## Approaches

| Approach | Trade-off |
|---|---|
| **Database + admin page + Telegram (chosen by the owner)** | Free and instant, keeps history; needs a bot set up once |
| Email | Slower to notice, can land in spam, needs a mail service |
| Admin page only | No outside service, but nobody is alerted |
| WhatsApp Business API | One channel, but needs Meta verification and can cost money |

Owner's decisions: optional phone number; without a number the shopper is formally asked to go to WhatsApp to confirm the order.

## What the shopper sees

The cart footer gets a phone field above the button. The button becomes **Sifariş et**.

```
Telefon nömrəsi (istəyə bağlı)
[ +994 __ ___ __ __ ]
Nömrəniz yalnız sifarişlə bağlı əlaqə üçün istifadə olunur.
[ Sifariş et ]
```

After the tap, the cart shows one of two results.

With a number:

```
Sifarişiniz qəbul edildi
Sifariş №1042
Sifarişi təsdiqləmək üçün əməkdaşımız tezliklə
sizinlə əlaqə saxlayacaq.
[ Alış-verişə davam et ]      WhatsApp-da yazın ↗
```

Without a number:

```
Sifarişinizi təsdiqləyin
Sifariş №1042
Sifarişinizin təsdiqlənməsi üçün, zəhmət olmasa, WhatsApp-a
keçid edin və hazır mesajı göndərin.
[ WhatsApp-a keçid et ↗ ]
```

English says the same. WhatsApp no longer opens by itself: it opens from the button on the result, for both cases.

Rules:

- Prices and stock are checked first, as today. If something changed, the cart shows the changes and the shopper taps again.
- With a number, the cart is emptied after the order is accepted. Without a number the cart stays, because the order still needs WhatsApp.
- Submitting the same unchanged cart again does not create a second order. It returns the same number. If a phone number was added the second time, it is added to that order and Telegram gets the message again with the number.
- Changing the cart, or a price change in it, starts a new order.
- If the order cannot be saved because of a server or network error, the cart offers the WhatsApp button with the message but without an order number, so the sale is not lost.
- An invalid number shows an error at the field. Accepted: Azerbaijani numbers as `0501234567`, `501234567` or `+994501234567`, and international numbers starting with `+` (8–15 digits). Stored as `+` and digits.

The WhatsApp message keeps the compact format. Its first line carries the number: `Salam, Best Secret! Sifariş №1042:` (`Hello, Best Secret! Order №1042:`).

## What the team sees in Telegram

Always in Azerbaijani, whatever language the shopper used:

```
🛍 Yeni sifariş №1042
📞 +994 50 123 45 67        (or: Nömrə yoxdur, WhatsApp təsdiqi gözlənilir)

1. Best Secret Sidr ətri, 100 ml
2 × 80 AZN = 160 AZN (−20%)
https://bestsecret.az/mehsul/sidr-etri

Cəmi: 160 AZN (qənaət: 40 AZN)
Admin paneldə aç
```

The last line links to the order in the admin panel. A long order is cut to Telegram's 4096-character limit with "… və daha N məhsul"; the total and the admin link always stay.

## What the owner sees in the admin panel

New menu item **Sifarişlər**, with the count of new orders beside it.

- List: number, date (Baku time), phone, item count, total, status. Newest first, paged. Filter by status, search by number or phone.
- Order: lines as they were at the time of the order with links to the products, totals, language, phone with call and WhatsApp links, whether Telegram received it.
- Status: `Yeni`, `Təsdiqləndi`, `Çatdırıldı`, `Ləğv edildi`. Any status can be changed to any other, so a mistake can be undone.

The admin panel is available in both languages, as today.

## How it works

Follows the existing layout: `BestSecret.Orders` (contracts), `BestSecret.Orders.Implementation`, `BestSecret.Orders.Tests`, and controllers in `BestSecret.Api/Features`.

**Data.** Migration `0009`:

- `orders`: `id`, `number` (identity from 1001, unique), `client_key` (uuid, unique), `status`, `phone` (nullable), `language`, `currency_code`, `subtotal`, `savings`, `total`, `created_at`, `status_changed_at`, `alert_requested_at`, `telegram_sent_at` (nullable), `telegram_attempts`, `telegram_next_attempt_at`.
- `order_lines`: a copy of brand, names, slugs, volume, colour, unit price, sale price, discount, quantity and line total. `variant_id` is kept without blocking product deletion, so old orders survive catalog changes.

**API.**

| Method | Route | Purpose |
|---|---|---|
| POST | `api/v1/orders` | Create: `clientKey`, `lines`, `phone`, `language`, `expectedTotal`. Returns `number` |
| GET | `api/v1/admin/orders` | List: `status`, `search`, `page`, `pageSize` |
| GET | `api/v1/admin/orders/{id}` | One order |
| GET | `api/v1/admin/orders/new-count` | Count for the menu |
| PATCH | `api/v1/admin/orders/{id}/status` | Change the status |

- The server calculates prices itself through the existing cart validation. If its total differs from `expectedTotal`, it answers 409 and the cart refreshes. Unavailable lines are left out; an order with none available is rejected.
- `clientKey` is generated in the browser, kept with the cart, and replaced when the cart or its prices change. The unique column makes repeats safe, including two at the same moment. A repeat is matched by key. It must have the same lines and total, and the order must still be new, otherwise 409 and the browser starts a new key. A key is also replaced after 24 hours.
- Creating is limited to 10 requests per minute per IP address. Going over the limit counts as "cannot be saved", so the shopper still gets WhatsApp.

**Telegram.** The order is saved first. A background worker then sends unsent orders, woken by each new order and also checking every 30 seconds. After a failure it waits longer each time (up to 15 minutes), respects Telegram's `retry_after`, and stops 24 hours after the alert was requested (when the order was created, or when a number was added later). An unsent order is marked in the admin panel. In rare cases, such as a restart in the middle of sending, a message may arrive twice; it is never silently lost.

**Configuration.** `TG__BOT__API__TOKEN` (the owner's name for it) and `TG__CHAT__ID` in the ignored `.env` files, passed to the API in `deploy/docker-compose.yml`, with blank entries in both `.env.example` files. When either is blank, Telegram is off and everything else works. Local and test environments leave them blank.

**Secrets and privacy.**

- The Telegram address contains the bot token, and .NET logs request addresses by default. That logging is removed for this client, and errors are logged without the address.
- Phone numbers are never written to logs.
- Phone numbers are sent to the Telegram group, so only staff should be members.

## Tests

- Unit: phone normalising, Telegram text (escaping, cutting), retry timing, order creation rules, WhatsApp message with and without a number, cart key handling.
- Integration (Postgres): create, repeat, simultaneous repeat, adding a number later, price mismatch, unavailable lines, rate limit, admin list, status change, admin routes rejecting signed-out visitors, worker against a fake Telegram server.
- E2e: order with a number, order without a number ending in WhatsApp, WhatsApp still offered when the orders API fails, the order appearing in the admin panel. The existing checkout test is updated.

## Rollout

1. The owner creates a bot with @BotFather, adds it to a staff group and puts the token and chat id into `deploy/.env` on the server. The token is never sent in chat or committed.
2. Push to `master`; the migration runs on start.
3. The owner places one test order on the live site.

Steps 1 and 2 can happen in either order. Orders are saved without Telegram until it is configured.

## Left to the builder

Exact spacing and styling of the cart result and admin page within the existing look, translation key names, index choice, and the internal split of the Telegram worker.
