CREATE OR REPLACE FUNCTION lab09.book(
    p_request_id text,
    p_passenger_id text,
    p_trip_id text
)
RETURNS bigint
LANGUAGE plpgsql
AS $$
DECLARE
v_booking_id bigint;
    v_existing_passenger text;
    v_existing_trip text;
BEGIN
    -- First check whether this request ID already exists.
SELECT id, passenger_id, trip_id
INTO v_booking_id, v_existing_passenger, v_existing_trip
FROM lab09.bookings
WHERE request_id = p_request_id;

IF FOUND THEN
        -- A request ID cannot be reused with different details.
        IF v_existing_passenger <> p_passenger_id
           OR v_existing_trip <> p_trip_id THEN
            RAISE EXCEPTION
                'Request ID % already exists with different details',
                p_request_id;
END IF;

        -- Return the original booking, even if the trip is now full.
RETURN v_booking_id;
END IF;

    -- Insert and reserve a seat in one protected operation.
BEGIN
INSERT INTO lab09.bookings (
    request_id,
    passenger_id,
    trip_id
)
VALUES (
           p_request_id,
           p_passenger_id,
           p_trip_id
       )
    RETURNING id INTO v_booking_id;

-- Atomically check availability and reserve a seat.
UPDATE lab09.trips
SET reserved_seats = reserved_seats + 1
WHERE id = p_trip_id
  AND status = 'Scheduled'
  AND reserved_seats < capacity;

IF NOT FOUND THEN
            RAISE EXCEPTION
                'Trip % is unavailable or has no available seats',
                p_trip_id;
END IF;

RETURN v_booking_id;

EXCEPTION WHEN unique_violation THEN

        -- Another transaction may have inserted this request ID.
SELECT id, passenger_id, trip_id
INTO v_booking_id, v_existing_passenger, v_existing_trip
FROM lab09.bookings
WHERE request_id = p_request_id;

IF NOT FOUND THEN
            RAISE;
END IF;

        -- Verify that the repeated request has identical details.
        IF v_existing_passenger <> p_passenger_id
           OR v_existing_trip <> p_trip_id THEN
            RAISE EXCEPTION
                'Request ID % already exists with different details',
                p_request_id;
END IF;

RETURN v_booking_id;
END;
END;
$$;
