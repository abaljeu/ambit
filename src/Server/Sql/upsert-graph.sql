
                    INSERT INTO graph (singleton, root_id, revision) VALUES (1, @root, @rev)
                    ON CONFLICT (singleton) DO UPDATE SET root_id = @root, revision = @rev
                    