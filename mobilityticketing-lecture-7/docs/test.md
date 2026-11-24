# Lecture 7 – Implementation

This document contains the commands and expected results for testing the implemented operations in MobilityTicketing Lecture 7.

## 1. Build and prepare the application

Before testing, build the application and tests:

```bash
docker compose build app tests
```

Reset the database to restore the original fixture:

```bash
docker compose run --rm app reset
```

The default fixture contains:
- 4 routes
- 9 trips
- Default time window: 23 October 2026, 06:00–07:00 UTC

---

## 2. ReadOverviewQuery – Live departure board

```bash
docker compose run --rm app overview
```

Expected result:

| Route | Name | Scheduled trips | Next departure |
|---|---|---:|---|
| R1 | City Loop | 2 | 06:00 |
| R2 | Campus Line | 2 | 06:10 |
| R3 | Airport Express | 0 | null |
| R4 | Harbour Shuttle | 0 | null |

Expected performance:

```json
{
  "ExecutedReadCommands": 1,
  "MaterializedRoutes": 0,
  "MaterializedTrips": 0
}
```

---

## 3. CancelTripCommand – Cancel trips

Reset the database before starting this group of tests:

```bash
docker compose run --rm app reset
```

### Test 3.1 – Cancel an existing scheduled trip

```bash
docker compose run --rm app cancel T102
```

Expected result:

```text
Cancelled
```

### Test 3.2 – Cancel the same trip again

```bash
docker compose run --rm app cancel T102
```

Expected result:

```text
AlreadyCancelled
```

### Test 3.3 – Cancel a nonexistent trip

```bash
docker compose run --rm app cancel DOES-NOT-EXIST
```

Expected result:

```text
NotFound
```

### Test 3.4 – Verify cancellation on the live board

```bash
docker compose run --rm app overview
```

Expected result:

| Route | Name | Scheduled trips | Next departure |
|---|---|---:|---|
| R1 | City Loop | 1 | 06:20 |
| R2 | Campus Line | 2 | 06:10 |
| R3 | Airport Express | 0 | null |
| R4 | Harbour Shuttle | 0 | null |

---

## 4. RenameRouteCommand – Rename routes

Reset the database before starting:

```bash
docker compose run --rm app reset
```

### Test 4.1 – Rename an existing route

```bash
docker compose run --rm app rename R1 "City Ring"
```

Expected result:

```text
Renamed
```

### Test 4.2 – Rename with leading and trailing whitespace

```bash
docker compose run --rm app rename R1 "  New City Ring  "
```

Expected result:

```text
Renamed
```

The stored name should be:

```text
New City Ring
```

### Test 4.3 – Rename a nonexistent route

```bash
docker compose run --rm app rename UNKNOWN "New Name"
```

Expected result:

```text
NotFound
```

### Verify the updated route name

After running Test 4.2:

```bash
docker compose run --rm app overview
```

Expected route:

| Route | Name | Scheduled trips |
|---|---|---:|
| R1 | New City Ring | 2 |

---


## 5. BookTripCommand – Book trips

Reset the database before starting:

```bash
docker compose run --rm app reset
```

### Test 5.1 – Book an existing scheduled trip

```bash
docker compose run --rm app book T201 campus-1
```

Expected result:

```json
{
  "Status": "Booked",
  "Receipt": {
    "RequestId": "campus-1",
    "TripId": "T201",
    "BookedAtUtc": "<booking timestamp>"
  }
}
```

A booking should be created with the supplied request ID and trip ID.

### Test 5.2 – Repeat the same booking request

```bash
docker compose run --rm app book T201 campus-1
```

Expected result:

```json
{
  "Status": "AlreadyBooked",
  "Receipt": {
    "RequestId": "campus-1",
    "TripId": "T201",
    "BookedAtUtc": "<same booking timestamp as Test 5.1>"
  }
}
```

The original receipt must be returned. No second booking should be created.

### Test 5.3 – Reuse the request ID for another trip

```bash
docker compose run --rm app book T202 campus-1
```

Expected result:

```json
{
  "Status": "RequestConflict",
  "Receipt": null
}
```

The same request ID cannot be used to book a different trip.

### Test 5.4 – Book a nonexistent trip

```bash
docker compose run --rm app book DOES-NOT-EXIST test-1
```

Expected result:

```json
{
  "Status": "NotFound",
  "Receipt": null
}
```

### Test 5.5 – Attempt to book a cancelled trip

First cancel the trip:

```bash
docker compose run --rm app cancel T102
```

Expected result:

```text
Cancelled
```

Then attempt to book it:

```bash
docker compose run --rm app book T102 cancelled-1
```

Expected result:

```json
{
  "Status": "Cancelled",
  "Receipt": null
}
```

A cancelled trip cannot receive a new booking.

---

## 6. PublishSnapshotCommand and ReadSnapshotQuery – Published snapshots

Reset the database before starting:

```bash
docker compose run --rm app reset
```

### Test 6.1 – Publish a new snapshot

```bash
docker compose run --rm app publish morning
```

Expected result:

```text
Published
```

### Test 6.2 – Publish the same snapshot again

```bash
docker compose run --rm app publish morning
```

Expected result:

```text
AlreadyPublished
```

### Test 6.3 – Read the published snapshot

```bash
docker compose run --rm app snapshot morning
```

Expected result:

The snapshot should contain:

- ID: `morning`
- FromUtc: `2026-10-23T06:00:00Z`
- ToUtc: `2026-10-23T07:00:00Z`
- Original publication timestamp
- Four saved route entries

Expected route values:

| Route ID | Route name | Scheduled trips | Next departure |
|---|---|---:|---|
| R1 | City Loop | 2 | 06:00 |
| R2 | Campus Line | 2 | 06:10 |
| R3 | Airport Express | 0 | null |
| R4 | Harbour Shuttle | 0 | null |

### Test 6.4 – Verify snapshot immutability

Rename an existing route:

```bash
docker compose run --rm app rename R1 "New City Loop"
```

Expected result:

```text
Renamed
```

Read the existing snapshot again:

```bash
docker compose run --rm app snapshot morning
```

Expected result:

The snapshot should still contain:

```text
R1 – City Loop
```

The snapshot must preserve the original route name, even though the live route has been renamed.

Verify the live overview:

```bash
docker compose run --rm app overview
```

Expected result:

```text
R1 – New City Loop
```

This confirms that the live data has changed while the published snapshot remains unchanged.

### Test 6.5 – Publish a different snapshot after the route rename

```bash
docker compose run --rm app publish revised
```

Expected result:

```text
Published
```

Read the new snapshot:

```bash
docker compose run --rm app snapshot revised
```

Expected result:

```text
R1 – New City Loop
```

The new snapshot should contain the updated route name, while the original `morning` snapshot should still contain `City Loop`.

---

## 7. Run the test suites

Run the following commands to execute the different test suites.

### Starter tests

```bash
docker compose run --rm tests --filter Category=Starter
```

### Acceptance tests

```bash
docker compose run --rm tests --filter Category=Acceptance
```

### Student tests

```bash
docker compose run --rm tests --filter Category=Student
```



