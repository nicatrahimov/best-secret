-- BirMarket opens a product by its number alone; the next sync replaces this with the full address.
ALTER TABLE birmarket_source_links ADD COLUMN IF NOT EXISTS product_url text;
UPDATE birmarket_source_links SET product_url = 'https://birmarket.az/product/' || source_id WHERE product_url IS NULL;

-- The importer also saved the 280 px copy (".../280/x.jpg") of an image it already had (".../1680/x.jpg").
-- Images and addresses were added in the same order, so they are paired by position, and only when no imported
-- image was removed since. The size check makes sure that a full-size image is never deleted.
WITH images AS (
    SELECT i.id, i.product_id, i.width, i.height,
           row_number() OVER (PARTITION BY i.product_id ORDER BY i.id) AS position,
           count(*) OVER (PARTITION BY i.product_id) AS total
    FROM product_images i
    WHERE i.is_imported
), addresses AS (
    SELECT p.id AS product_id, a.url, a.position, cardinality(p.import_image_urls) AS total,
           a.url ~ '/280/[^/]+$' AND regexp_replace(a.url, '/280/([^/]+)$', '/1680/\1') = ANY(p.import_image_urls) AS is_copy
    FROM products p
    CROSS JOIN LATERAL unnest(p.import_image_urls) WITH ORDINALITY AS a(url, position)
)
DELETE FROM product_images d
USING images i
JOIN addresses a ON a.product_id = i.product_id AND a.position = i.position AND a.total = i.total
WHERE d.id = i.id AND a.is_copy AND least(i.width, i.height) <= 280;

UPDATE products p
SET import_image_urls = ARRAY(
    SELECT a.url
    FROM unnest(p.import_image_urls) WITH ORDINALITY AS a(url, position)
    WHERE NOT (a.url ~ '/280/[^/]+$' AND regexp_replace(a.url, '/280/([^/]+)$', '/1680/\1') = ANY(p.import_image_urls))
    ORDER BY a.position)
WHERE EXISTS (SELECT 1 FROM unnest(p.import_image_urls) AS a(url) WHERE a.url ~ '/280/[^/]+$');

-- A retry must not download the copies again.
UPDATE birmarket_failed_imports f
SET image_urls = ARRAY(SELECT a.url FROM unnest(f.image_urls) WITH ORDINALITY AS a(url, position) WHERE a.url !~ '/280/[^/]+$' ORDER BY a.position)
WHERE EXISTS (SELECT 1 FROM unnest(f.image_urls) AS a(url) WHERE a.url ~ '/280/[^/]+$');
