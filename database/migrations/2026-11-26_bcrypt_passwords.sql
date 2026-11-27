-- One-time update for databases loaded before 2026-11-26, when passwords were base64-encoded.
-- Decodes each password and replaces it with a salted BCrypt hash. Already-hashed rows are skipped.
BEGIN;

CREATE EXTENSION IF NOT EXISTS pgcrypto;

UPDATE users
SET password_hash = crypt(convert_from(decode(password_hash, 'base64'), 'UTF8'), gen_salt('bf', 10))
WHERE password_hash NOT LIKE '$2%';

COMMIT;
