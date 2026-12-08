DROP TRIGGER IF EXISTS ambit_test_fail_first_projection ON graph;
DROP TRIGGER IF EXISTS ambit_test_log_projection ON graph;
DROP FUNCTION IF EXISTS ambit_test_fail_first_projection();
DROP FUNCTION IF EXISTS ambit_test_log_projection();
DROP TABLE IF EXISTS ambit_test_projection_writes;
DROP SEQUENCE IF EXISTS ambit_test_projection_fail_seq
