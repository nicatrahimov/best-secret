CREATE TABLE admin_notifications (
    id uuid PRIMARY KEY,
    severity text NOT NULL CHECK (severity IN ('success', 'warning', 'error')),
    message text NULL,
    added_products int NOT NULL DEFAULT 0,
    added_variants int NOT NULL DEFAULT 0,
    available_variants int NOT NULL DEFAULT 0,
    unavailable_variants int NOT NULL DEFAULT 0,
    warning_count int NOT NULL DEFAULT 0,
    occurred_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX ix_admin_notifications_recent ON admin_notifications (occurred_at DESC, id DESC);

CREATE TABLE admin_notification_reads (
    admin_id uuid NOT NULL REFERENCES admin_users(id) ON DELETE CASCADE,
    notification_id uuid NOT NULL REFERENCES admin_notifications(id) ON DELETE CASCADE,
    PRIMARY KEY (admin_id, notification_id)
);
