-- Design persistent storage for published dispatch plans in lab07.
-- Include the plan identity, time window, publication time and displayed values.
-- The contract defines behavior; the table layout is your choice.

CREATE TABLE IF NOT EXISTS lab07.published_snapshots
(
    id              text PRIMARY KEY,
    from_utc        timestamptz NOT NULL,
    to_utc          timestamptz NOT NULL,
    published_at_utc timestamptz NOT NULL,

    CONSTRAINT ck_published_snapshots_window
    CHECK (to_utc > from_utc)
    );

CREATE TABLE IF NOT EXISTS lab07.published_snapshot_routes
(
    snapshot_id          text NOT NULL,
    route_id             text NOT NULL,
    route_name           text NOT NULL,
    scheduled_trip_count integer NOT NULL,
    next_departure_utc   timestamptz NULL,

    PRIMARY KEY (snapshot_id, route_id),

    CONSTRAINT fk_snapshot_routes_snapshot
    FOREIGN KEY (snapshot_id)
    REFERENCES lab07.published_snapshots(id)
    ON DELETE CASCADE,

    CONSTRAINT ck_snapshot_routes_trip_count
    CHECK (scheduled_trip_count >= 0)
    );