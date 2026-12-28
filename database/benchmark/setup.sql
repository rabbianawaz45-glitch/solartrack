-- Speed test data (specification section 9): about 10,000 jobs and 50 staff.
-- Builds a SEPARATE database, solartrack_bench. The solartrack database is only read.
DROP DATABASE IF EXISTS solartrack_bench;
CREATE DATABASE solartrack_bench;
USE solartrack_bench;

CREATE TABLE users LIKE solartrack.users;
CREATE TABLE customers LIKE solartrack.customers;
CREATE TABLE sites LIKE solartrack.sites;
CREATE TABLE job_types LIKE solartrack.job_types;
CREATE TABLE checklist_items LIKE solartrack.checklist_items;
CREATE TABLE jobs LIKE solartrack.jobs;
CREATE TABLE job_status_history LIKE solartrack.job_status_history;
CREATE TABLE job_reports LIKE solartrack.job_reports;
CREATE TABLE report_photos LIKE solartrack.report_photos;
CREATE TABLE report_checklist_results LIKE solartrack.report_checklist_results;
CREATE TABLE duty_sessions LIKE solartrack.duty_sessions;
CREATE TABLE location_pings LIKE solartrack.location_pings;

INSERT INTO users SELECT * FROM solartrack.users WHERE email LIKE '%@solartrack.test';
INSERT INTO customers SELECT * FROM solartrack.customers;
INSERT INTO sites SELECT * FROM solartrack.sites;
INSERT INTO job_types SELECT * FROM solartrack.job_types;
INSERT INTO checklist_items SELECT * FROM solartrack.checklist_items;

SET SESSION cte_max_recursion_depth = 20000;

-- Top up to 50 staff.
SET @extra = 50 - (SELECT COUNT(*) FROM users);
INSERT INTO users (name, email, password_hash, role)
WITH RECURSIVE n (i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 50)
SELECT CONCAT('Bench Technician ', i), CONCAT('bench', i, '@bench.test'), '!bench', 'field_staff'
FROM n WHERE i <= @extra;

CREATE TEMPORARY TABLE t AS
  SELECT id, ROW_NUMBER() OVER (ORDER BY id) - 1 AS k FROM users WHERE role = 'field_staff';
CREATE TEMPORARY TABLE s AS SELECT id, ROW_NUMBER() OVER (ORDER BY id) - 1 AS k FROM sites;
CREATE TEMPORARY TABLE y AS SELECT id, ROW_NUMBER() OVER (ORDER BY id) - 1 AS k FROM job_types;
SET @tc = (SELECT COUNT(*) FROM t), @sc = (SELECT COUNT(*) FROM s), @yc = (SELECT COUNT(*) FROM y);
SET @today = DATE(UTC_TIMESTAMP() + INTERVAL 5 HOUR);
SET @planner = (SELECT MIN(id) FROM users WHERE role = 'planner');

-- Dates run from about 400 days ago to 14 days ahead.
INSERT INTO jobs (title, description, site_id, job_type_id, job_date, window_start, window_end,
                  assigned_to, status, created_by, started_at, completed_at)
WITH RECURSIVE n (i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < 10000),
d AS (SELECT i, @today + INTERVAL (14 - (i MOD 415)) DAY AS job_date,
             MAKETIME(8 + (i MOD 8), 0, 0) AS ws FROM n),
j AS (SELECT d.*, CASE
        WHEN job_date < @today THEN CASE WHEN i MOD 100 < 90 THEN 'completed'
                                         WHEN i MOD 100 < 97 THEN 'failed' ELSE 'assigned' END
        WHEN job_date = @today AND i MOD 2 = 0 THEN 'started'
        WHEN i MOD 7 = 0 THEN 'created' ELSE 'assigned' END AS status FROM d)
SELECT CONCAT('Bench job ', j.i), 'Speed test data', s.id, y.id, j.job_date, j.ws, ADDTIME(j.ws, '02:00:00'),
       IF(j.status = 'created', NULL, t.id), j.status, @planner,
       IF(j.status IN ('started', 'completed', 'failed'), TIMESTAMP(j.job_date, j.ws) - INTERVAL 5 HOUR, NULL),
       IF(j.status = 'completed', TIMESTAMP(j.job_date, j.ws) - INTERVAL 4 HOUR, NULL)
FROM j
JOIN t ON t.k = j.i MOD @tc
JOIN s ON s.k = j.i MOD @sc
JOIN y ON y.k = j.i MOD @yc;

ANALYZE TABLE jobs;
SELECT (SELECT COUNT(*) FROM jobs) AS jobs, (SELECT COUNT(*) FROM users) AS staff;
SELECT status, COUNT(*) AS total FROM jobs GROUP BY status;
