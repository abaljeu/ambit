
                    SELECT id, text, name, css_classes::text, update_time, kind,
                           document_state, persist_state,
                           persisted_version, changed_version
                    FROM nodes
                    