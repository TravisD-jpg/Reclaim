-- One-time update for databases loaded before 2026-11-29.
-- Saved matches are generated data, so deleting a report or an item now removes its matches too.
BEGIN;

ALTER TABLE matchcandidates
    DROP CONSTRAINT matchcandidates_report_id_fkey,
    DROP CONSTRAINT matchcandidates_item_id_fkey,
    ADD CONSTRAINT matchcandidates_report_id_fkey
        FOREIGN KEY (report_id) REFERENCES lostreports (report_id) ON DELETE CASCADE,
    ADD CONSTRAINT matchcandidates_item_id_fkey
        FOREIGN KEY (item_id) REFERENCES items (item_id) ON DELETE CASCADE;

COMMIT;
