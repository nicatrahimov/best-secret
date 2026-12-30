<div align="center">

  <img src="./bestsecret-banner.gif" alt="BestSecret — Perfumery & Beauty. Discover your elegance." width="100%" />

  <h3>Discover. Shop. Indulge.</h3>

  A modern e-commerce experience for fragrances, cosmetics and beauty essentials.

  <a href="#about">About</a> ·
  <a href="#features">Features</a> ·
  <a href="#technology-stack">Tech Stack</a> ·
  <a href="#order-flow">Order Flow</a>

  <br /><br />

  <img alt="Angular" src="https://img.shields.io/badge/Angular-191919?style=flat-square&logo=angular&logoColor=E3BE79" />
  <img alt="ASP.NET Core" src="https://img.shields.io/badge/ASP.NET%20Core-191919?style=flat-square&logo=dotnet&logoColor=E3BE79" />
  <img alt="PostgreSQL" src="https://img.shields.io/badge/PostgreSQL-191919?style=flat-square&logo=postgresql&logoColor=E3BE79" />
  <img alt="WhatsApp" src="https://img.shields.io/badge/WhatsApp-191919?style=flat-square&logo=whatsapp&logoColor=E3BE79" />

</div>

---

## About

**BestSecret** is a beauty and lifestyle storefront designed to make discovering and purchasing products simple, elegant and accessible.

The platform combines a responsive customer-facing store with an administration panel for managing the product catalog. Instead of traditional online payments, customers can send their order directly to the store via WhatsApp.

## Features

| Storefront | Administration |
| :--- | :--- |
| Fragrances, cosmetics and more | Product and category management |
| Collections for men, women and kids | Product images and descriptions |
| Shopping cart and quantity controls | Regular and discounted pricing |
| English and Azerbaijani language options | Optional color and shade codes |
| WhatsApp-based checkout | Flexible catalog management |
| Mobile-friendly shopping experience | Centralized administration |

## Technology Stack

| Layer | Technology |
| :--- | :--- |
| Frontend | Angular |
| Backend | ASP.NET Core / C# |
| Database | PostgreSQL |
| Order integration | WhatsApp |

## Local Development

On Windows, use Windows PowerShell 5.1 or newer, Docker Desktop, the .NET 10 SDK, and Node 24.15 or later in Node 24. Copy `.env.example` to `.env` once and fill in the three credentials. An existing local database needs its current PostgreSQL password.

```powershell
.\dev.ps1
```

The script starts PostgreSQL, the API at port 5080, and Angular at port 4200. It installs frontend dependencies when needed and prints the storefront and admin addresses once they are ready. Press Ctrl+C to stop the API and Angular. PostgreSQL and its data stay available for the next run. See the [production deployment guide](deploy/README.md) for the VPS workflow.

### Logs

All local API and scraper logs are written to `logs/` at the repository root, regardless of the process working directory. Published applications outside the repository default to a `logs/` directory beside the executable. Set the process environment variable `BESTSECRET_LOG_DIR` before starting the applications to override the directory (relative values are resolved against the same root). This works on Windows, Linux and macOS.

- `logs/api.log`: API startup, errors and BirMarket sync progress, warnings and results.
- `logs/birmarket-sync.log`: BirMarket catalog scans, automatic imports, reconciliation and outcomes.
- `logs/birmarket-failed.log`: failed product imports with BirMarket product links, merchant, stage, HTTP status and error.
- `logs/scraper.log`: standalone scraper progress and results.
- `logs/import.log` and `logs/admin-maintenance.log`: API command-line maintenance.
- `logs/api-console.log`, `logs/api-console-error.log`, `logs/web.log`, `logs/web-error.log`: raw process output when using `dev.ps1`.

NLog rotates its files daily or at 10 MB and retains up to 30 archives per log in `logs/archive/`. The development script archives its previous raw process output at startup. Logs are excluded from Git. To follow API logs live:

```powershell
Get-Content ./logs/api.log -Tail 100 -Wait
```

On Linux/macOS use `tail -f logs/api.log`.

`ADMIN__PASSWORD` seeds the first admin only. If the local admin already exists, changing `.env` does not change its stored password. To explicitly reset the configured development admin (with PostgreSQL running):

```powershell
dotnet run --project backend/src/BestSecret.Api -- reset-dev-admin-password
```

The command is restricted to Development and the local `bestsecret` database on port 5433. It only updates the configured existing admin password, invalidating that account's previous sessions; it never deletes any data or creates additional users.

## Catalog Import

The [BirMarket catalog scraper](backend/src/BestSecret.CatalogScraper/README.md) collects products from the Bestsecret and TREND merchant catalogs. It imports only new products, leaving existing products untouched. Preview before applying:

```powershell
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release -- --max-pages 1
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release -- --apply
```

For ongoing synchronization open **Admin → Products → BirMarket catalog**. Add or enable/disable merchant links, set their numeric price priority (lowest number wins), and click **Sync BirMarket**. New products with verified names, category, audience, a price and at least one valid image are automatically published. The source name is used in both languages when no translation is available; unknown classifications use Other and General (General is internal, not a public audience filter). Prices and stock of BirMarket-linked variants update only when an administrator starts sync. Manual products are not touched, and products are never deleted.

The **Failed imports** section stores source links, merchant, error stage, HTTP status, failed-run count, and timestamps. A sync retries outstanding failures and incomplete imported products; **Retry failures** checks current merchant listings but imports only outstanding failed sources. Transient product and image HTTP failures are retried up to three total attempts. A product with at least one valid image can be published, and later retry appends missing images without removing previously imported ones. Retry-only does not mark unrelated products out of stock.

The admin products page identifies incomplete drafts by missing Azerbaijani/English names, category, audience and default variant. BirMarket synchronization reports failed imports, incomplete drafts and catalog safety warnings; the latest 50 warnings are available in a separate admin section and persist in PostgreSQL across restarts. Existing duplicate products are not reported as errors.

The admin header's notification bell shows the latest 50 synchronization outcomes and each administrator's unread count. Read state is persisted separately per administrator. In **Products**, select individual rows or the current page to bulk activate/deactivate, assign categories or assign audiences. Assignment adds by default; explicitly choosing replacement removes the previous assignments for that field. Bulk edits are atomic and incomplete products cannot be activated.

Development demo catalog seeding has been removed. Use the scraper's `--clear-demo` preview and `--clear-demo --apply` to remove existing local demo records without touching real catalog products or admin data.

## Order Flow

```mermaid
flowchart LR
    A[Discover products] --> B[Add to cart]
    B --> C[Review order]
    C --> D[Send via WhatsApp]
    D --> E[Confirm with store]
    classDef accent fill:#211c15,stroke:#c9a76c,color:#f4e5c7;
    class A,B,C,D,E accent;
```

No integrated payment gateway is required. The checkout message includes the selected products and quantities, allowing the customer and store to complete the order directly.

---

<div align="center">

  **BEST SECRET**

  <sub>Elegance in every detail.</sub>

</div>
