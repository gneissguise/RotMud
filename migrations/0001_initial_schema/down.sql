-- 0001_initial_schema, down.
--
-- The whole baseline, in one step. Going below version 1 leaves an empty file, so
-- this is the script that drops every character, every board, and every area a
-- builder saved. The runner refuses to reach it without --force, and the runbook
-- asks for a backup first.
--
-- Indexes go with their tables, but they are dropped first anyway so the order
-- reads as the reverse of up.sql rather than relying on that rule.

DROP INDEX IF EXISTS ux_wizlist_name;
DROP TABLE IF EXISTS wizlist;

DROP INDEX IF EXISTS ix_reports_channel;
DROP TABLE IF EXISTS reports;

DROP TABLE IF EXISTS notes;
DROP TABLE IF EXISTS world_documents;
DROP TABLE IF EXISTS area_documents;

DROP INDEX IF EXISTS ux_bans_name;
DROP TABLE IF EXISTS bans;

DROP INDEX IF EXISTS ix_characters_clan;
DROP INDEX IF EXISTS ix_characters_level;
DROP INDEX IF EXISTS ux_characters_name;
DROP TABLE IF EXISTS characters;
