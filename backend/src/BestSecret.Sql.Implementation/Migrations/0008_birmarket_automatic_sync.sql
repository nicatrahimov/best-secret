ALTER TABLE birmarket_stores ADD COLUMN priority integer NOT NULL DEFAULT 100 CHECK (priority BETWEEN 1 AND 10000);
UPDATE birmarket_stores SET priority = CASE merchant_key WHEN '15647' THEN 1 WHEN '16289' THEN 2 ELSE 100 END;

ALTER TABLE audiences DROP CONSTRAINT audiences_code_check;
ALTER TABLE audiences ADD CONSTRAINT audiences_code_check CHECK (code IN ('men','women','kids','general'));
INSERT INTO audiences (id, code, sort_order, name_az, name_en, slug_az, slug_en)
VALUES (uuidv7(), 'general', 4, 'Ümumi', 'General', 'umumi', 'general') ON CONFLICT (code) DO NOTHING;

CREATE TABLE birmarket_failed_imports (
    source_id text PRIMARY KEY,
    product_url text NOT NULL,
    product_name text NULL,
    merchant_name text NOT NULL,
    stage text NOT NULL,
    message text NOT NULL,
    http_status integer NULL,
    image_urls text[] NOT NULL DEFAULT '{}',
    attempts integer NOT NULL DEFAULT 1,
    first_failed_at timestamptz NOT NULL DEFAULT now(),
    last_failed_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_birmarket_failed_imports_recent ON birmarket_failed_imports(last_failed_at DESC);
