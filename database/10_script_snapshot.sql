-- NULL means no snapshot. An empty string records an empty script.
ALTER TABLE content_status_history ADD COLUMN IF NOT EXISTS script_snapshot TEXT;
