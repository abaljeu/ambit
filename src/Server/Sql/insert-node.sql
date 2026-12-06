
                        INSERT INTO nodes (
                            id, text, name, css_classes, update_time, kind,
                            document_state, persist_state,
                            persisted_version, changed_version
                        )
                        VALUES (
                            @id, @text, @name, CAST(@css AS jsonb), @update_time, @kind,
                            @document_state, @persist_state,
                            @persisted_version, @changed_version
                        )
                        