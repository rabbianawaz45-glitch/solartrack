-- =====================================================================
-- SolarTrack seed data. Run once, after schema.sql, on an empty database:
--   mysql -u root -p solartrack < seed.sql
--
-- Contains: the five fixed job types and their checklists, demo users,
-- and demo customers with sites in Lahore (coordinates are approximate).
--
-- Demo users have password_hash = '!pending'. That value never matches any
-- password; the API's start-up seeder (development only) replaces it with a
-- real hash of the demo password (see the main README). Jobs are created
-- through the app so that every job gets its status-history rows.
-- =====================================================================

USE solartrack;

-- ---------- Job types (fixed starting data) ----------
INSERT INTO job_types (id, name) VALUES
  (1, 'Survey'),
  (2, 'Installation'),
  (3, 'Maintenance'),
  (4, 'Fault repair'),
  (5, 'Inspection');

-- ---------- Checklists ----------
INSERT INTO checklist_items (job_type_id, label, sort_order, is_required) VALUES
  -- Survey
  (1, 'Roof area and orientation measured', 1, 1),
  (1, 'Shading checked',                    2, 1),
  (1, 'Electrical panel inspected',         3, 1),
  (1, 'Monthly electricity usage noted',    4, 0),
  -- Installation
  (2, 'Panel mounting checked',             1, 1),
  (2, 'Inverter powered on',                2, 1),
  (2, 'Earthing tested',                    3, 1),
  (2, 'Cabling and conduit secured',        4, 1),
  (2, 'System demonstrated to customer',    5, 0),
  -- Maintenance
  (3, 'Panels cleaned',                     1, 1),
  (3, 'Connections inspected',              2, 1),
  (3, 'Inverter readings recorded',         3, 1),
  (3, 'Mounting bolts checked',             4, 0),
  -- Fault repair
  (4, 'Fault cause identified',             1, 1),
  (4, 'Faulty part repaired or replaced',   2, 1),
  (4, 'System tested after repair',         3, 1),
  -- Inspection
  (5, 'Visual inspection of panels',        1, 1),
  (5, 'Earthing and protection checked',    2, 1),
  (5, 'Inverter status checked',            3, 1),
  (5, 'Output reading recorded',            4, 0);

-- ---------- Demo users ----------
INSERT INTO users (id, name, email, password_hash, role) VALUES
  (1, 'Office Admin',     'admin@solartrack.test',   '!pending', 'administrator'),
  (2, 'Planner One',      'planner@solartrack.test', '!pending', 'planner'),
  (3, 'Technician A',     'techa@solartrack.test',   '!pending', 'field_staff'),
  (4, 'Technician B',     'techb@solartrack.test',   '!pending', 'field_staff'),
  (5, 'Technician C',     'techc@solartrack.test',   '!pending', 'field_staff'),
  (6, 'Technician D',     'techd@solartrack.test',   '!pending', 'field_staff');

-- ---------- Demo customers and sites (names match the specification wireframes) ----------
INSERT INTO customers (id, name, phone, email) VALUES
  (1,  'Khan residence',       '0300 1234501', 'khan@example.test'),
  (2,  'Al-Noor Mart',         '0300 1234502', 'alnoor@example.test'),
  (3,  'Sunrise Bakery',       '0300 1234503', 'sunrise@example.test'),
  (4,  'Green Valley School',  '0300 1234504', 'greenvalley@example.test'),
  (5,  'Ali Traders',          '0300 1234505', 'alitraders@example.test'),
  (6,  'Noor Textile Mill',    '0300 1234506', 'noortextile@example.test'),
  (7,  'Rehman Villa',         '0300 1234507', 'rehman@example.test'),
  (8,  'Hamid residence',      '0300 1234508', 'hamid@example.test'),
  (9,  'City Pharmacy',        '0300 1234509', 'citypharmacy@example.test'),
  (10, 'Zubair Clinic',        '0300 1234510', 'zubair@example.test'),
  (11, 'Haider Steel',         '0300 1234511', 'haidersteel@example.test');

INSERT INTO sites (customer_id, address, latitude, longitude) VALUES
  (1,  'House 12, Gulberg III, Lahore',          31.512800, 74.348000),
  (2,  'Main Boulevard, DHA Phase 5, Lahore',    31.468600, 74.410100),
  (3,  'Block C, Model Town, Lahore',            31.482600, 74.323900),
  (4,  'Main Road, Bahria Town, Lahore',         31.369000, 74.183000),
  (5,  'Mall Road, Lahore Cantt',                31.505000, 74.370000),
  (6,  'Valencia Town, Lahore',                  31.423000, 74.257000),
  (7,  'Block D, Wapda Town, Lahore',            31.435000, 74.262000),
  (8,  'Street 4, Johar Town, Lahore',           31.469700, 74.272800),
  (9,  'Phase 6, DHA, Lahore',                   31.470500, 74.445000),
  (10, 'Block B, Model Town, Lahore',            31.486000, 74.327000),
  (11, 'Kot Lakhpat Industrial Area, Lahore',    31.462000, 74.299000);
