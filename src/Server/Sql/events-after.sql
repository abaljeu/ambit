
                    SELECT event_id, payload FROM events
                    WHERE event_id > @after
                    ORDER BY event_id ASC
                    