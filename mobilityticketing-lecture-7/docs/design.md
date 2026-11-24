# Design decision


## Command and query paths

The application separates commands and queries.

**Queries:**

- `ReadOverviewQuery`: Reads route and trip data from `routes` and `trips`.
- `ReadSnapshotQuery`: Reads saved data from `published_snapshots` and `published_snapshot_routes`.

**Commands:**

- `CancelTripCommand`: Updates the trip status in `trips`.
- `RenameRouteCommand`: Updates the route name in `routes`.
- `BookTripCommand`: Checks `trips` and creates a record in `bookings`.
- `PublishSnapshotCommand`: Reads `routes` and `trips`, then saves a copy in `published_snapshots` and `published_snapshot_routes`.

## Design comparison

Two approaches were considered for reading the departure board. The first approach loads Route and Trip entities into the application and calculates the results in C#. The second approach uses a SQL query to calculate the scheduled trip count and next departure directly in the database. I chose the SQL approach because it retrieves only the required information, reduces data transfer and avoids loading unnecessary entities.

When a trip is cancelled, its status is updated to `Cancelled`. The trip is not deleted. A published snapshot stores a copy of the displayed route names, trip counts and departure times. Therefore, later changes to the live database do not affect an existing snapshot.

Booking uses one transaction for checking the request, locking the trip and creating the booking. Publishing uses one transaction for checking the snapshot ID, reading the overview and saving the snapshot header and route details. Both operations commit only when all steps succeed.

