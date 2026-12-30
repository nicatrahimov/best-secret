# BirMarket catalog scraper

This .NET console application fetches catalog listings for Bestsecret (15647) and TREND (16289), follows pagination, extracts product details, prepares the existing Best Secret catalog JSON format, and invokes the existing catalog importer in **insert-only** mode. The normal API import command keeps its previous upsert behavior.

## Admin synchronization

The Products page in the admin panel has a **BirMarket catalog** card. The database migration `0005_birmarket_sync.sql` seeds the two original merchants and creates a persistent store/source registry. Add a public BirMarket merchant URL or toggle its enabled state under Manage stores. Database-backed console imports also use the enabled registry; `--fetch-only` uses the original two URLs because it does not access PostgreSQL.

Click **Sync BirMarket** to enqueue an authenticated background job. Only one job can run per API instance; progress/status is polled by the admin panel, and leaving the page does not stop the job. The current job status is held in memory (an API restart stops the current run). The job collects the complete active store listings and fetches details for unknown source IDs, automatically publishes complete new products, retries incomplete imports, adds clearly identified new size or color variants to existing BirMarket products, and records the source links per store/variant. Existing manual products are never overwritten. Prices of BirMarket-linked variants are refreshed from the enabled merchant with the highest priority (lowest numeric value), only on an explicit sync. Presence in a priced merchant listing is used as a stock signal; an imported variant is unavailable only after all its known sources are absent. A disabled store's last known presence is deliberately retained. An unpriced but observed source is not treated as deleted. Products are never physically deleted by sync.

An incomplete catalog scan aborts before import. Detail/import/mapping errors, changed enabled stores, or a sudden drop of more than half of a previously tracked catalog (at least 20 sources) suppress missing-product updates to avoid incorrect stock changes. The admin result shows these warnings. A legitimate empty catalog that cannot be distinguished from a broken response is also rejected. Manual products and their availability are excluded from reconciliation. Restart the API after deployment so all migrations apply, including `0008` for store priority, neutral audience and failed imports. The failed imports panel persists the direct product URL, stage, HTTP status and retry history; retry-only does not change unrelated stock.

Run from the repository root. The database and `.env` setup are the same as for the API. The console defaults to Development unless `DOTNET_ENVIRONMENT` or `ASPNETCORE_ENVIRONMENT` specifies another environment. It uses the API project's content root so development images are written to the same storage location. For deployed installations set `BESTSECRET_API_CONTENT_ROOT` and an absolute `STORAGE__IMAGESPATH` matching the API.

## Commands

```powershell
# Small preview: fetch the first page of each merchant and check against PostgreSQL (no database writes).
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release -- --max-pages 1

# Full preview, including duplicate checks against all current products.
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release

# Full automatic fetch and insert-only import.
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release -- --apply

# Apply a previously reviewed JSON file without accessing BirMarket again.
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release -- --from-catalog artifacts/birmarket/catalog.json --apply

# Fetch/export without PostgreSQL (useful for diagnosing the live site).
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release -- --fetch-only --max-pages 1

# Prefer TREND's price if both merchants publish the same item (default: Bestsecret first).
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release -- --prefer-trend --apply
```

The output directory defaults to `artifacts/birmarket/` (gitignored). `--output <path>` changes the catalog path. A scrape report contains selected merchant URLs/prices, candidate counts and failures; the import report records `created`, `skipped`, and `error` rows. An individual invalid product is excluded; a missing/unrecognized catalog page stops the run before import. A non-zero exit code indicates errors. Run jobs sequentially, not concurrently.

## Remove demo catalog before import (local development only)

```powershell
# Preview the exact selected demo products and unused demo categories.
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release -- --clear-demo

# Delete the selected demo rows, their dependent variants/images, and image folders.
dotnet run --project backend/src/BestSecret.CatalogScraper -c Release -- --clear-demo --apply
```

The cleanup is restricted to the local Development database (`bestsecret`, port 5433). It matches only historical demo product reference IDs in `LegacyDemoCatalog.cs`; no seed product data is retained. Categories must match the seed's exact names, initial sort order and parent, and are preserved if they are used by non-demo products, contain non-deletable children, or no demo product references remain. Admins, audiences, settings, real products and test code are not modified. Database changes are transactional; image folders are cleaned after commit and any failures are printed. The demo startup seeder has been removed.

## Duplicate and import rules

- Merchant listings use the BirMarket product ID as a stable reference (`birmarket:<id>`, without merchant ID). Shared IDs are fetched only once, and already-known references are not fetched at all in database-backed mode.
- Store prices come only from the merchant listing; product detail pages may show other sellers' prices, so those are never used.
- Clearly equivalent brand/model names are normalized across the fetched batch and the full database, including products without an external reference. Existing products are **not** updated, reactivated, repriced, or given extra variants/images.
- For the new batch, clearly distinct known volumes of the same model are imported as variants; repeated volumes use the preferred merchant's price. Unclear sizes are not guessed. Brand aliases and basic Azerbaijani/English name normalization are used, not probabilistic fuzzy matching, and do not cover every possible spelling or translation. Barcode-based matching is not implemented because the product model does not currently store it.
- Existing catalog categories are reused when recognizable; missing recognized taxonomy categories are created only if needed by fetched products. AZ product names, merchant prices, and available product metadata/images are imported. The scraper uses the source name in both languages when no translation is supplied, determines category and audience from structured metadata and names, and uses Other/General when uncertain. Priced merchant listings establish availability. Admin sync publishes products only once at least one valid image is available; the standalone file import remains insert-only.
- The scraper uses public HTML and structured product metadata, not a private marketplace API; requests are throttled and failures reported. If BirMarket changes its public markup or blocks automated requests, the parser must be reviewed. A live run requires network access and permission to use the merchant catalog data.

## Verification

```powershell
dotnet test --project backend/tests/BestSecret.CatalogScraper.Tests
dotnet test --project backend/tests/BestSecret.Api.Tests
```
