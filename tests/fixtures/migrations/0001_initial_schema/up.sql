-- 0001_initial_schema (fixture), up.
--
-- The fixture corpus keeps its own one-table schema so a migration test does not
-- depend on the shape of the shipped baseline. It is deliberately unrelated to
-- any table the engine reads.

CREATE TABLE IF NOT EXISTS fixture_rows (
    id   INTEGER PRIMARY KEY,
    name TEXT    NOT NULL
);
