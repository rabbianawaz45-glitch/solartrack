-- =====================================================================
-- SolarTrack database schema (MySQL 8.0.16 or newer)
-- Built from section 4 of the SolarTrack Specification Document.
--
-- Run once on an empty server:   mysql -u root -p < schema.sql
-- To start over:                 DROP DATABASE solartrack;  then run again.
--
-- Conventions
--  * Table and column names are lower snake_case (works on Windows and Linux).
--  * All timestamps are UTC (DATETIME(3)). The application writes UTC_TIMESTAMP(3).
--    job_date, window_start and window_end are local (Lahore) date and time.
--  * Booleans are TINYINT(1) (0 or 1).
--  * Photos and signatures are files on disk; only paths and SHA-256 hashes live here.
-- =====================================================================

CREATE DATABASE IF NOT EXISTS solartrack
  CHARACTER SET utf8mb4
  COLLATE utf8mb4_0900_ai_ci;

USE solartrack;

-- ---------------------------------------------------------------------
-- users  (entity: User)
-- Users are deactivated, never deleted, so job history stays intact.
-- ---------------------------------------------------------------------
CREATE TABLE users (
  id             INT          NOT NULL AUTO_INCREMENT,
  name           VARCHAR(100) NOT NULL,
  email          VARCHAR(255) NOT NULL,
  password_hash  VARCHAR(255) NOT NULL,
  role           ENUM('planner','field_staff','administrator') NOT NULL,
  is_active      TINYINT(1)   NOT NULL DEFAULT 1,
  created_at     DATETIME(3)  NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  updated_at     DATETIME(3)  NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  UNIQUE KEY uq_users_email (email)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- customers  (entity: Customer)
-- ---------------------------------------------------------------------
CREATE TABLE customers (
  id          INT          NOT NULL AUTO_INCREMENT,
  name        VARCHAR(150) NOT NULL,
  phone       VARCHAR(30)  NOT NULL,
  email       VARCHAR(255) NOT NULL,
  created_at  DATETIME(3)  NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  updated_at  DATETIME(3)  NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- sites  (entity: Site)
-- One customer can have several sites. Jobs inherit the site's coordinates.
-- ---------------------------------------------------------------------
CREATE TABLE sites (
  id           INT           NOT NULL AUTO_INCREMENT,
  customer_id  INT           NOT NULL,
  address      VARCHAR(300)  NOT NULL,
  latitude     DECIMAL(9,6)  NOT NULL,
  longitude    DECIMAL(9,6)  NOT NULL,
  created_at   DATETIME(3)   NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  updated_at   DATETIME(3)   NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  CONSTRAINT fk_sites_customer FOREIGN KEY (customer_id) REFERENCES customers (id),
  CONSTRAINT ck_sites_latitude  CHECK (latitude  BETWEEN -90  AND 90),
  CONSTRAINT ck_sites_longitude CHECK (longitude BETWEEN -180 AND 180)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- job_types  (entity: JobType) - fixed starting data, see seed.sql
-- is_active hides a type from new jobs; it is changed directly in the database.
-- ---------------------------------------------------------------------
CREATE TABLE job_types (
  id          INT          NOT NULL AUTO_INCREMENT,
  name        VARCHAR(60)  NOT NULL,
  is_active   TINYINT(1)   NOT NULL DEFAULT 1,
  created_at  DATETIME(3)  NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  UNIQUE KEY uq_job_types_name (name)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- checklist_items  (entity: ChecklistItem) - the checklist template of a job type
-- ---------------------------------------------------------------------
CREATE TABLE checklist_items (
  id           INT           NOT NULL AUTO_INCREMENT,
  job_type_id  INT           NOT NULL,
  label        VARCHAR(200)  NOT NULL,
  sort_order   INT           NOT NULL,
  is_required  TINYINT(1)    NOT NULL DEFAULT 1,
  created_at   DATETIME(3)   NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  UNIQUE KEY uq_checklist_order (job_type_id, sort_order),
  CONSTRAINT fk_checklist_job_type FOREIGN KEY (job_type_id) REFERENCES job_types (id)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- jobs  (entity: Job)
-- One job, one technician, one date. version supports safe concurrent edits.
-- A job removed before it is started is only flagged is_deleted (soft delete).
-- ---------------------------------------------------------------------
CREATE TABLE jobs (
  id            INT           NOT NULL AUTO_INCREMENT,
  title         VARCHAR(150)  NOT NULL,
  description   TEXT          NOT NULL,
  site_id       INT           NOT NULL,
  job_type_id   INT           NOT NULL,
  job_date      DATE          NOT NULL,
  window_start  TIME          NOT NULL,
  window_end    TIME          NOT NULL,
  priority      ENUM('low','normal','high') NOT NULL DEFAULT 'normal',
  assigned_to   INT           NULL,
  status        ENUM('created','assigned','started','completed','failed') NOT NULL DEFAULT 'created',
  version       INT           NOT NULL DEFAULT 1,
  created_by    INT           NOT NULL,
  started_at    DATETIME(3)   NULL,
  completed_at  DATETIME(3)   NULL,
  follow_up_of  INT           NULL,
  is_deleted    TINYINT(1)    NOT NULL DEFAULT 0,
  deleted_by    INT           NULL,
  deleted_at    DATETIME(3)   NULL,
  created_at    DATETIME(3)   NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  updated_at    DATETIME(3)   NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  -- day view, technician queries and the dashboard (section 4.1 indexes)
  KEY idx_jobs_day    (job_date, assigned_to, status),
  KEY idx_jobs_status (status, job_date),
  CONSTRAINT fk_jobs_site        FOREIGN KEY (site_id)      REFERENCES sites (id),
  CONSTRAINT fk_jobs_job_type    FOREIGN KEY (job_type_id)  REFERENCES job_types (id),
  CONSTRAINT fk_jobs_assigned_to FOREIGN KEY (assigned_to)  REFERENCES users (id),
  CONSTRAINT fk_jobs_created_by  FOREIGN KEY (created_by)   REFERENCES users (id),
  CONSTRAINT fk_jobs_deleted_by  FOREIGN KEY (deleted_by)   REFERENCES users (id),
  CONSTRAINT fk_jobs_follow_up   FOREIGN KEY (follow_up_of) REFERENCES jobs (id),
  CONSTRAINT ck_jobs_window  CHECK (window_end > window_start),
  CONSTRAINT ck_jobs_version CHECK (version >= 1),
  -- a Created job has no technician; every later status has one
  CONSTRAINT ck_jobs_assignment CHECK ((status = 'created') = (assigned_to IS NULL)),
  CONSTRAINT ck_jobs_deleted CHECK (
       (is_deleted = 0 AND deleted_by IS NULL     AND deleted_at IS NULL)
    OR (is_deleted = 1 AND deleted_by IS NOT NULL AND deleted_at IS NOT NULL))
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- job_status_history  (entity: JobStatusHistory)
-- Append-only audit trail. Rows are inserted, never updated or deleted
-- (enforced by the triggers below). Written in the same transaction as the
-- change to jobs. Office actions set client_action_at = received_at.
-- ---------------------------------------------------------------------
CREATE TABLE job_status_history (
  id                  INT           NOT NULL AUTO_INCREMENT,
  job_id              INT           NOT NULL,
  old_status          ENUM('created','assigned','started','completed','failed') NULL,
  new_status          ENUM('created','assigned','started','completed','failed') NOT NULL,
  changed_by          INT           NOT NULL,
  assigned_to         INT           NULL,
  reason              VARCHAR(1000) NULL,
  old_job_date        DATE          NULL,
  new_job_date        DATE          NULL,
  change_note         VARCHAR(500)  NULL,
  arrival_distance_m  DECIMAL(10,1) NULL,
  arrival_latitude    DECIMAL(9,6)  NULL,
  arrival_longitude   DECIMAL(9,6)  NULL,
  arrival_accuracy_m  DECIMAL(8,1)  NULL,
  arrival_flagged     TINYINT(1)    NOT NULL DEFAULT 0,
  client_action_at    DATETIME(3)   NOT NULL,
  received_at         DATETIME(3)   NOT NULL,
  clock_flagged       TINYINT(1)    NOT NULL DEFAULT 0,
  client_request_id   CHAR(36)      NULL,
  created_at          DATETIME(3)   NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  UNIQUE KEY uq_history_client_request (client_request_id),
  KEY idx_history_job (job_id),
  CONSTRAINT fk_history_job         FOREIGN KEY (job_id)      REFERENCES jobs (id),
  CONSTRAINT fk_history_changed_by  FOREIGN KEY (changed_by)  REFERENCES users (id),
  CONSTRAINT fk_history_assigned_to FOREIGN KEY (assigned_to) REFERENCES users (id)
) ENGINE=InnoDB;

DELIMITER $$
CREATE TRIGGER trg_job_status_history_no_update
BEFORE UPDATE ON job_status_history FOR EACH ROW
BEGIN
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'job_status_history is append-only: rows cannot be updated';
END$$

CREATE TRIGGER trg_job_status_history_no_delete
BEFORE DELETE ON job_status_history FOR EACH ROW
BEGIN
  SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'job_status_history is append-only: rows cannot be deleted';
END$$
DELIMITER ;

-- ---------------------------------------------------------------------
-- duty_sessions  (entity: DutySession)
-- A technician is on duty only while a session is open (ended_at is NULL).
-- open_user_id is a helper column (not part of the entity fields): it holds
-- user_id while the session is open, and a UNIQUE index on it guarantees a
-- user never has two open sessions. To replace a session, close the old one
-- (end_reason 'replaced') and then insert the new one in one transaction.
-- ---------------------------------------------------------------------
CREATE TABLE duty_sessions (
  id           INT          NOT NULL AUTO_INCREMENT,
  user_id      INT          NOT NULL,
  started_at   DATETIME(3)  NOT NULL,
  ended_at     DATETIME(3)  NULL,
  end_reason   ENUM('manual','timeout','replaced') NULL,
  open_user_id INT GENERATED ALWAYS AS (IF(ended_at IS NULL, user_id, NULL)) STORED,
  created_at   DATETIME(3)  NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  UNIQUE KEY uq_one_open_session (open_user_id),
  KEY idx_sessions_user (user_id, started_at),
  CONSTRAINT fk_sessions_user FOREIGN KEY (user_id) REFERENCES users (id),
  CONSTRAINT ck_sessions_end CHECK (
       (ended_at IS NULL AND end_reason IS NULL)
    OR (ended_at IS NOT NULL AND end_reason IS NOT NULL AND ended_at >= started_at))
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- location_pings  (entity: LocationPing)
-- Recorded only while on duty: every ping references a duty session.
-- Pings are sent live and never queued offline.
-- ---------------------------------------------------------------------
CREATE TABLE location_pings (
  id               INT           NOT NULL AUTO_INCREMENT,
  user_id          INT           NOT NULL,
  duty_session_id  INT           NOT NULL,
  latitude         DECIMAL(9,6)  NOT NULL,
  longitude        DECIMAL(9,6)  NOT NULL,
  accuracy_m       DECIMAL(8,1)  NOT NULL,
  recorded_at      DATETIME(3)   NOT NULL,
  received_at      DATETIME(3)   NOT NULL,
  clock_flagged    TINYINT(1)    NOT NULL DEFAULT 0,
  created_at       DATETIME(3)   NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  KEY idx_pings_user_time (user_id, recorded_at),
  KEY idx_pings_session   (duty_session_id),
  CONSTRAINT fk_pings_user    FOREIGN KEY (user_id)         REFERENCES users (id),
  CONSTRAINT fk_pings_session FOREIGN KEY (duty_session_id) REFERENCES duty_sessions (id),
  CONSTRAINT ck_pings_latitude  CHECK (latitude  BETWEEN -90  AND 90),
  CONSTRAINT ck_pings_longitude CHECK (longitude BETWEEN -180 AND 180)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- job_reports  (entity: JobReport)
-- One report per job, submitted while the job is Started. outcome 'failed'
-- is a failure report: only notes are required, so the signature may be empty.
-- ---------------------------------------------------------------------
CREATE TABLE job_reports (
  id                    INT           NOT NULL AUTO_INCREMENT,
  job_id                INT           NOT NULL,
  outcome               ENUM('completed','failed') NOT NULL,
  notes                 TEXT          NOT NULL,
  signature_path        VARCHAR(500)  NULL,
  signature_hash        CHAR(64)      NULL,
  report_hash           CHAR(64)      NOT NULL,
  submitted_at          DATETIME(3)   NOT NULL,
  submitted_by          INT           NOT NULL,
  submitted_latitude    DECIMAL(9,6)  NULL,
  submitted_longitude   DECIMAL(9,6)  NULL,
  client_request_id     CHAR(36)      NOT NULL,
  created_at            DATETIME(3)   NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  UNIQUE KEY uq_reports_job (job_id),
  UNIQUE KEY uq_reports_client_request (client_request_id),
  CONSTRAINT fk_reports_job          FOREIGN KEY (job_id)       REFERENCES jobs (id),
  CONSTRAINT fk_reports_submitted_by FOREIGN KEY (submitted_by) REFERENCES users (id),
  CONSTRAINT ck_reports_signature CHECK ((signature_path IS NULL) = (signature_hash IS NULL)),
  CONSTRAINT ck_reports_position  CHECK ((submitted_latitude IS NULL) = (submitted_longitude IS NULL))
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- report_checklist_results  (entity: ReportChecklistResult)
-- The answers to the job type's checklist; one answer per item per report.
-- ---------------------------------------------------------------------
CREATE TABLE report_checklist_results (
  id                INT         NOT NULL AUTO_INCREMENT,
  report_id         INT         NOT NULL,
  checklist_item_id INT         NOT NULL,
  is_checked        TINYINT(1)  NOT NULL,
  created_at        DATETIME(3) NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  UNIQUE KEY uq_result_report_item (report_id, checklist_item_id),
  CONSTRAINT fk_results_report FOREIGN KEY (report_id)         REFERENCES job_reports (id),
  CONSTRAINT fk_results_item   FOREIGN KEY (checklist_item_id) REFERENCES checklist_items (id)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- report_photos  (entity: ReportPhoto)
-- A report has one or more photos. Files live on disk (outside the web root).
-- ---------------------------------------------------------------------
CREATE TABLE report_photos (
  id          INT           NOT NULL AUTO_INCREMENT,
  report_id   INT           NOT NULL,
  file_path   VARCHAR(500)  NOT NULL,
  file_hash   CHAR(64)      NOT NULL,
  caption     VARCHAR(255)  NULL,
  taken_at    DATETIME(3)   NOT NULL,
  created_at  DATETIME(3)   NOT NULL DEFAULT (UTC_TIMESTAMP(3)),
  PRIMARY KEY (id),
  KEY idx_photos_report (report_id),
  CONSTRAINT fk_photos_report FOREIGN KEY (report_id) REFERENCES job_reports (id)
) ENGINE=InnoDB;
