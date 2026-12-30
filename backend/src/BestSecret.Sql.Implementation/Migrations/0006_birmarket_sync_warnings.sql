CREATE TABLE birmarket_sync_warnings (
    id uuid PRIMARY KEY,
    job_id uuid NOT NULL,
    severity text NOT NULL CHECK (severity IN ('warning', 'error')),
    message text NOT NULL,
    occurred_at timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX ix_birmarket_sync_warnings_recent ON birmarket_sync_warnings (occurred_at DESC, id DESC);
