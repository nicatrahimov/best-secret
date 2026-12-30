-- An address already entered in the admin settings is kept.
UPDATE store_settings
SET tiktok_url = 'https://www.tiktok.com/@_bestsecret', updated_at = now()
WHERE NULLIF(btrim(tiktok_url), '') IS NULL;
