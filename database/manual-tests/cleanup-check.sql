-- Expected: 'Cleanup Old' is now 'Former user'; 'Cleanup Recent' is unchanged and has exactly 1 session.
USE solartrack;

SELECT name, email FROM users
WHERE name IN ('Cleanup Old', 'Cleanup Recent', 'Former user');

SELECT COUNT(*) AS sessions_left FROM duty_sessions
WHERE user_id = (SELECT id FROM users WHERE email = 'recent@cleanup.test');
