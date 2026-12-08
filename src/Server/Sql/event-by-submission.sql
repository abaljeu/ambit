
                    SELECT event_id, payload, recorded_at FROM events
                    WHERE submission_id = @id
                    