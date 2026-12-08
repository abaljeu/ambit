DROP TRIGGER IF EXISTS ambit_test_fail_first_projection ON graph;
DROP TRIGGER IF EXISTS ambit_test_log_projection ON graph;
DROP FUNCTION IF EXISTS ambit_test_fail_first_projection();
DROP FUNCTION IF EXISTS ambit_test_log_projection();
DROP TABLE IF EXISTS ambit_test_projection_writes;
DROP SEQUENCE IF EXISTS ambit_test_projection_fail_seq;
CREATE SEQUENCE ambit_test_projection_fail_seq;
CREATE TABLE ambit_test_projection_writes (
id serial PRIMARY KEY, revision int NOT NULL);
CREATE FUNCTION ambit_test_fail_first_projection()
RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
IF nextval('ambit_test_projection_fail_seq') = 1 THEN
RAISE EXCEPTION 'projection failed';
END IF;
RETURN NEW;
END $$;
CREATE FUNCTION ambit_test_log_projection()
RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
INSERT INTO ambit_test_projection_writes (revision)
VALUES (NEW.revision);
RETURN NEW;
END $$;
CREATE TRIGGER ambit_test_fail_first_projection
BEFORE INSERT OR UPDATE ON graph
FOR EACH ROW EXECUTE PROCEDURE ambit_test_fail_first_projection();
CREATE TRIGGER ambit_test_log_projection
AFTER INSERT OR UPDATE ON graph
FOR EACH ROW EXECUTE PROCEDURE ambit_test_log_projection()
