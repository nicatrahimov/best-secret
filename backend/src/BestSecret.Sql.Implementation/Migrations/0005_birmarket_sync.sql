CREATE TABLE birmarket_stores (
    id uuid PRIMARY KEY,
    merchant_key text NOT NULL UNIQUE,
    name text NOT NULL,
    catalog_url text NOT NULL,
    is_enabled boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now()
);

INSERT INTO birmarket_stores (id, merchant_key, name, catalog_url) VALUES
    (uuidv7(), '15647', 'Bestsecret', 'https://birmarket.az/merchant/15647-bestsecret'),
    (uuidv7(), '16289', 'TREND', 'https://birmarket.az/merchant/16289-trend');

CREATE TABLE birmarket_source_links (
    store_id uuid NOT NULL REFERENCES birmarket_stores(id) ON DELETE CASCADE,
    source_id text NOT NULL,
    variant_id uuid NOT NULL REFERENCES product_variants(id) ON DELETE CASCADE,
    is_present boolean NOT NULL DEFAULT true,
    last_seen_at timestamptz NOT NULL DEFAULT now(),
    PRIMARY KEY (store_id, source_id)
);
CREATE INDEX ix_birmarket_source_links_variant ON birmarket_source_links(variant_id);
CREATE INDEX ix_birmarket_source_links_source ON birmarket_source_links(source_id);
