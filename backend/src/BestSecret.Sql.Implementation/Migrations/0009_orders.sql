CREATE TABLE orders (
    id uuid PRIMARY KEY,
    number bigint GENERATED ALWAYS AS IDENTITY (START WITH 1001) UNIQUE,
    client_key uuid NOT NULL UNIQUE,
    status text NOT NULL DEFAULT 'new' CHECK (status IN ('new', 'confirmed', 'delivered', 'cancelled')),
    phone text NULL,
    language text NOT NULL CHECK (language IN ('az', 'en')),
    currency_code text NOT NULL,
    subtotal numeric(12,2) NOT NULL,
    savings numeric(12,2) NOT NULL,
    total numeric(12,2) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    status_changed_at timestamptz NOT NULL DEFAULT now(),
    alert_requested_at timestamptz NOT NULL DEFAULT now(),
    telegram_sent_at timestamptz NULL,
    telegram_attempts int NOT NULL DEFAULT 0,
    telegram_next_attempt_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_orders_recent ON orders (created_at DESC, number DESC);
CREATE INDEX ix_orders_unsent ON orders (telegram_next_attempt_at) WHERE telegram_sent_at IS NULL;

-- A copy of what was ordered. variant_id has no foreign key, so catalog changes never touch old orders.
CREATE TABLE order_lines (
    order_id uuid NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    position int NOT NULL,
    variant_id uuid NOT NULL,
    brand text NOT NULL,
    name_az text NOT NULL,
    name_en text NOT NULL,
    slug_az text NOT NULL,
    slug_en text NOT NULL,
    volume text NULL,
    color_az text NULL,
    color_en text NULL,
    color_code text NULL,
    price numeric(10,2) NOT NULL,
    sale_price numeric(10,2) NULL,
    discount_percent int NOT NULL,
    quantity int NOT NULL CHECK (quantity > 0),
    line_total numeric(12,2) NOT NULL,
    PRIMARY KEY (order_id, position)
);
