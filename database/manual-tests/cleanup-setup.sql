-- Manual test: 12-month cleanup (specification 8.1). Use on a LOCAL development database only.
-- 1. Run this file.  2. Restart the API (cleanup runs at start-up).  3. Run cleanup-check.sql.
USE solartrack;

DELETE FROM duty_sessions WHERE user_id IN (SELECT id FROM users WHERE email LIKE '%@cleanup.test');
DELETE FROM users WHERE email LIKE '%@cleanup.test';

INSERT INTO users (name, email, password_hash, role, is_active, updated_at) VALUES
  ('Cleanup Old',    'old@cleanup.test',    '!test', 'field_staff', 0, UTC_TIMESTAMP(3) - INTERVAL 13 MONTH),
  ('Cleanup Recent', 'recent@cleanup.test', '!test', 'field_staff', 0, UTC_TIMESTAMP(3) - INTERVAL 11 MONTH);

SET @recent = (SELECT id FROM users WHERE email = 'recent@cleanup.test');
INSERT INTO duty_sessions (user_id, started_at, ended_at, end_reason) VALUES
  (@recent, UTC_TIMESTAMP(3) - INTERVAL 13 MONTH, UTC_TIMESTAMP(3) - INTERVAL 13 MONTH, 'manual'),
  (@recent, UTC_TIMESTAMP(3) - INTERVAL 11 MONTH, UTC_TIMESTAMP(3) - INTERVAL 11 MONTH, 'manual');
