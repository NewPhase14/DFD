-- Write your experimental DROP INDEX and CREATE INDEX statements here.
-- Test one candidate at a time. Drop only indexes you created for this experiment.
-- The primary-key index is part of the starting schema and must stay.
    
    
drop index if exists lab08.idx_trips_route;
drop index if exists lab08.idx_trips_route_status_departure;
drop index if exists lab08.idx_trips_scheduled_route_departure;
/*
CREATE INDEX idx_trips_route
    ON lab08.trips (route_id);
*/


--Chosen index
CREATE INDEX idx_trips_route_status_departure
    ON lab08.trips (
                    route_id,
                    status,
                    scheduled_departure_utc,
                    id
        );
 
/*
--AI suggestion
CREATE INDEX idx_trips_scheduled_route_departure
    ON lab08.trips (
                    route_id,
                    scheduled_departure_utc,
                    id
        )
    WHERE status = 'Scheduled';
*/