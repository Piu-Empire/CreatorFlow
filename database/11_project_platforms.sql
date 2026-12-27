-- CreatorFlow - Project platform settings (Cài đặt dự án / Nền tảng).
-- Apply only after review, backup and approval of the target database.
-- Prerequisite: schema 01 (projects, platforms), migration 08 (platform catalog).
-- Not applied by the app.

BEGIN;

CREATE TABLE project_platforms (
    project_id BIGINT NOT NULL REFERENCES projects(project_id) ON DELETE CASCADE,
    platform_id BIGINT NOT NULL REFERENCES platforms(platform_id) ON DELETE RESTRICT,
    PRIMARY KEY (project_id, platform_id)
);

-- Backfill: mỗi project hiện tại bật toàn bộ nền tảng đang hoạt động.
INSERT INTO project_platforms (project_id, platform_id)
SELECT p.project_id, pf.platform_id
FROM projects p
CROSS JOIN platforms pf
WHERE pf.is_active = TRUE;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.tables
        WHERE table_schema = current_schema() AND table_name = 'project_platforms'
    ) THEN
        RAISE EXCEPTION 'project_platforms table missing after migration';
    END IF;
    IF EXISTS (SELECT 1 FROM projects) AND NOT EXISTS (SELECT 1 FROM project_platforms) THEN
        RAISE EXCEPTION 'project_platforms backfill produced no rows while projects exist';
    END IF;
END $$;

COMMIT;
