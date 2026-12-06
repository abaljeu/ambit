
                DROP TABLE IF EXISTS snapshots;
                DROP TABLE IF EXISTS changes;

                CREATE TABLE IF NOT EXISTS events (
                    event_id        INT          PRIMARY KEY,
                    submission_id   UUID         NOT NULL,
                    payload         TEXT         NOT NULL,
                    recorded_at     TIMESTAMPTZ  DEFAULT NOW()
                );

                CREATE UNIQUE INDEX IF NOT EXISTS idx_events_submission_id
                    ON events (submission_id);

                CREATE TABLE IF NOT EXISTS graph (
                    singleton   SMALLINT PRIMARY KEY DEFAULT 1 CHECK (singleton = 1),
                    root_id     UUID         NOT NULL,
                    revision    INT          NOT NULL
                );

                CREATE TABLE IF NOT EXISTS nodes (
                    id            UUID         PRIMARY KEY,
                    text          TEXT         NOT NULL,
                    name          TEXT         NULL,
                    css_classes   JSONB        NOT NULL,
                    update_time   TIMESTAMPTZ  NOT NULL
                        DEFAULT '0001-01-01T00:00:00Z'
                );

                ALTER TABLE nodes
                    ADD COLUMN IF NOT EXISTS update_time TIMESTAMPTZ;

                UPDATE nodes
                SET update_time = '0001-01-01T00:00:00Z'::timestamptz
                WHERE update_time IS NULL;

                ALTER TABLE nodes
                    ALTER COLUMN update_time SET NOT NULL;

                ALTER TABLE nodes
                    ALTER COLUMN update_time
                    SET DEFAULT '0001-01-01T00:00:00Z';

                ALTER TABLE nodes
                    ADD COLUMN IF NOT EXISTS kind TEXT NOT NULL DEFAULT 'normal';

                ALTER TABLE nodes
                    ADD COLUMN IF NOT EXISTS document_state TEXT NOT NULL DEFAULT 'current';

                ALTER TABLE nodes
                    ADD COLUMN IF NOT EXISTS persist_state TEXT NOT NULL DEFAULT 'persisted';

                ALTER TABLE nodes
                    ADD COLUMN IF NOT EXISTS persisted_version
                    INTEGER NOT NULL DEFAULT 0;

                ALTER TABLE nodes
                    ADD COLUMN IF NOT EXISTS changed_version
                    INTEGER NOT NULL DEFAULT 0;

                UPDATE nodes
                SET kind = 'workspace'
                WHERE id = '00000000-0000-0000-0000-000000000000';

                UPDATE nodes
                SET kind = 'workspaces'
                WHERE id = '00000000-0000-0000-0000-000000000002';

                UPDATE nodes
                SET kind = 'trash'
                WHERE id = '00000000-0000-0000-0000-000000000001';

                CREATE TABLE IF NOT EXISTS node_children (
                    parent_id   UUID         NOT NULL REFERENCES nodes (id) ON DELETE CASCADE,
                    ordinal     INT          NOT NULL,
                    child_id    UUID         NOT NULL REFERENCES nodes (id) ON DELETE CASCADE,
                    ownership   TEXT         NOT NULL CHECK (ownership IN ('owner','ref')),
                    PRIMARY KEY (parent_id, ordinal)
                );

                CREATE INDEX IF NOT EXISTS idx_node_children_child
                    ON node_children (child_id);
            