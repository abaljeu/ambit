CREATE OR REPLACE FUNCTION ambit_test_event_before_projection()
RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE rev integer;
BEGIN
SELECT revision INTO rev FROM graph WHERE singleton = 1;
IF rev IS NOT NULL AND rev >= NEW.event_id THEN
RAISE EXCEPTION 'projection revision % is at or past event %', rev, NEW.event_id;
END IF;
RETURN NEW;
END $$;
DROP TRIGGER IF EXISTS ambit_test_event_before_projection ON events;
CREATE TRIGGER ambit_test_event_before_projection
BEFORE INSERT ON events FOR EACH ROW
EXECUTE PROCEDURE ambit_test_event_before_projection()
