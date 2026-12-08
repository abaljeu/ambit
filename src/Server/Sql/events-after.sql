
                    SELECT event_id, payload, recorded_at FROM events
                    WHERE event_id > @after
                    ORDER BY event_id ASC
                    