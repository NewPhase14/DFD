## 4. Test the cached search

For each test, record:
- Cache key
- Data source
- Returned trip IDs
- MongoDB-call count
- Elapsed time

### Test A: Repeat a search

**Steps:**
1. Delete the exact morning key.
2. Run the morning search twice within 20 seconds.

**First search:**
```text
Cached successfully
[{"CityId":"CPH","RouteId":"LINE-M2","FromStopId":"STOP-NORREPORT","ToStopId":"STOP-AIRPORT","TripId":"LAB05-T-OK","DepartureUtc":"2026-10-02T06:20:00+00:00","ArrivalUtc":"2026-10-02T06:40:00+00:00","AvailableSeats":10,"Price":36.00,"Currency":"DKK"}]
MongoDB calls: 1
```

**Second search (within 20 seconds):**
```text
Cache hit for key: search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T06%3A00%3A00.0000000Z:2026-10-02T07%3A00%3A00.0000000Z
[{"CityId":"CPH","RouteId":"LINE-M2","FromStopId":"STOP-NORREPORT","ToStopId":"STOP-AIRPORT","TripId":"LAB05-T-OK","DepartureUtc":"2026-10-02T06:20:00+00:00","ArrivalUtc":"2026-10-02T06:40:00+00:00","AvailableSeats":10,"Price":36.00,"Currency":"DKK"}]
MongoDB calls: 0
```

### Test B: Cache an empty result
**Steps:**
1. Run the evening search twice

**First search:**
```text
Cached successfully
[]
MongoDB calls: 1
```

**Second search (within 20 seconds):**
```text
Cache hit for key: search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T18%3A00%3A00.0000000Z:2026-10-02T19%3A00%3A00.0000000Z
[]
MongoDB calls: 0
```

### Test C: Expire a result
**Steps:**
1. Set the morning search key's remaining lifetime to one second:
    ```bash
    docker compose exec -T redis redis-cli EXPIRE 'YOUR-KEY' 1
    ```
2. Wait until TTL returns -2, indicating that the key has expired and no longer exists.
3. Run the morning search again.

Replace YOUR-KEY with the exact key printed by the program.

**Result:**
Cache miss because the key has expired. The application retrieves the journeys from MongoDB and caches the result again.


### Test D: Store an invalid value
**Steps:**
1. Replace the cached value with invalid JSON:
    ```bash
    docker compose exec -T redis redis-cli SET 'YOUR-KEY' 'not-json' EX 20
    ```
2. Run the search.
3. Repeat the test with readable JSON containing an incorrect schemaVersion.
4. Repeat the test with readable JSON missing the items property.

**Invalid JSON - Command:**
```bash
docker compose exec -T redis redis-cli SET search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T06%3A00%3A00.0000000Z:2026-10-02T07%3A00%3A00.0000000Z 'not-json' EX 20
```

**Invalid JSON - Output:**
```text
Invalid JSON in cache for key: search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T06%3A00%3A00.0000000Z:2026-10-02T07%3A00%3A00.0000000Z
Cached successfully
[{"CityId":"CPH","RouteId":"LINE-M2","FromStopId":"STOP-NORREPORT","ToStopId":"STOP-AIRPORT","TripId":"LAB05-T-OK","DepartureUtc":"2026-10-02T06:20:00+00:00","ArrivalUtc":"2026-10-02T06:40:00+00:00","AvailableSeats":10,"Price":36.00,"Currency":"DKK"}]
MongoDB calls: 1
```

**Readable JSON with incorrect schemaVersion - Command:**
```bash
    docker compose exec -T redis redis-cli SET search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T06%3A00%3A00.0000000Z:2026-10-02T07%3A00%3A00.0000000Z '{"CityId":"CPH","RouteId":"LINE-M2","FromStopId":"STOP-NORREPORT","ToStopId":"STOP-AIRPORT","TripId":"LAB05-T-OK","DepartureUtc":"2026-10-02T06:20:00+00:00","ArrivalUtc":"2026-10-02T06:40:00+00:00","AvailableSeats":10,"Price":36.00,"Currency":"DKK"}' EX 20
```

**Readable JSON with incorrect schemaVersion - Output:**
```text
Invalid cache for key: search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T06%3A00%3A00.0000000Z:2026-10-02T07%3A00%3A00.0000000Z
Cached successfully
[{"CityId":"CPH","RouteId":"LINE-M2","FromStopId":"STOP-NORREPORT","ToStopId":"STOP-AIRPORT","TripId":"LAB05-T-OK","DepartureUtc":"2026-10-02T06:20:00+00:00","ArrivalUtc":"2026-10-02T06:40:00+00:00","AvailableSeats":10,"Price":36.00,"Currency":"DKK"}]
MongoDB calls: 1
```

**Readable JSON missing the items property - Command:**
```bash
    docker compose exec -T redis redis-cli SET search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T06%3A00%3A00.0000000Z:2026-10-02T07%3A00%3A00.0000000Z '{"CatchedAtUtc":"2026-11-04T20:00:00Z"}' EX 20
```

**Readable JSON missing the items property - Output:**
```text
Invalid cache for key: search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T06%3A00%3A00.0000000Z:2026-10-02T07%3A00%3A00.0000000Z
Cached successfully
[{"CityId":"CPH","RouteId":"LINE-M2","FromStopId":"STOP-NORREPORT","ToStopId":"STOP-AIRPORT","TripId":"LAB05-T-OK","DepartureUtc":"2026-10-02T06:20:00+00:00","ArrivalUtc":"2026-10-02T06:40:00+00:00","AvailableSeats":10,"Price":36.00,"Currency":"DKK"}]
MongoDB calls: 1
```

## 5. Cancel a cached departure
**Steps:**
1. Reset the MongoDB test data and delete the morning key.
    ```bash
    docker compose exec -T mongo \
    mongosh --quiet --file /scripts/lecture05/reset.js
    ```
2. Temporarily set the cache expiry to five minutes.
3. Run the morning search to cache its result.
4. Use last week's update to cancel every copy of LAB05-T-OK in MongoDB.
    ```bash
    docker compose exec -T mongo \
    mongosh --quiet --file /scripts/lecture05/updates.js     
    ```
5. Run the uncached search.
**Output:**
```text
[]
MongoDB calls: 1
```
6. Run the cached search before the key expires.
**Output:**
```text
Cache hit for key: search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T06%3A00%3A00.0000000Z:2026-10-02T07%3A00%3A00.0000000Z
[{"CityId":"CPH","RouteId":"LINE-M2","FromStopId":"STOP-NORREPORT","ToStopId":"STOP-AIRPORT","TripId":"LAB05-T-OK","DepartureUtc":"2026-10-02T06:20:00+00:00","ArrivalUtc":"2026-10-02T06:40:00+00:00","AvailableSeats":10,"Price":36.00,"Currency":"DKK"}]
MongoDB calls: 0
```
7. Delete the exact morning key.
```bash 
  docker compose exec -T redis redis-cli EXPIRE search:v2:LAB06:CPH:STOP-NORREPORT:STOP-AIRPORT:2026-10-02T06%3A00%3A00.0000000Z:2026-10-02T07%3A00%3A00.0000000Z 1
  ```
8. Run the cached search again.
9. **Output:**
```text
Cached successfully
[]
MongoDB calls: 1
```

**Explain**
1. What the passenger saw before and after deletion?
Before deletion:
- The passenger could still see LAB05-T-OK as an available journey, even though it had already been cancelled in MongoDB.
- This happened because the application returned the cached Redis result instead of querying MongoDB.

After deletion:
- The passenger saw an empty result ([]).
- Deleting the Redis key forced the application to query MongoDB again, where the journey had already been cancelled.

This demonstrates cache invalidation: removing outdated cached data so the application retrieves fresh data from the database.

2. What would happen if MongoDB had not yet received the cancellation?
- If the Redis key was deleted before MongoDB received the cancellation, the application would query MongoDB and still find LAB05-T-OK.
- It would then cache the outdated journey again.

3. Why an in-progress search could write an old result back after deletion?

This can happen because two operations execute concurrently:
1. A passenger searches for a journey.
2. The application queries MongoDB and retrieves LAB05-T-OK.
3. Another operation cancels the journey and deletes the Redis key.
4. The original search finishes and writes its previously retrieved result into Redis.
   The outdated journey is now back in the cache, even though the cache entry was deleted.

This is called a race condition, where the order in which concurrent operations finish affects the final result.

The main problem is that deleting a cache entry does not stop an already-running request from writing outdated data back into Redis.

## 6. Stop Redis
### Test A: Redis is unavailable

**Objective:** Verify that the application can still retrieve journey results from MongoDB when Redis is unavailable.

**Steps:**
1. Stop only Redis using:
    ```bash
   docker compose stop redis
   ```
2. Run the journey search
3. Record the elapsed execution time.

**Output:**
```text
Cache unavailable
Cache unavailable
[{"CityId":"CPH","RouteId":"LINE-M2","FromStopId":"STOP-NORREPORT","ToStopId":"STOP-AIRPORT","TripId":"LAB05-T-OK","DepartureUtc":"2026-10-02T06:20:00+00:00","ArrivalUtc":"2026-10-02T06:40:00+00:00","AvailableSeats":10,"Price":36.00,"Currency":"DKK"}]
MongoDB calls: 1
```

Elapsed time: 14 seconds

### Test B: Redis and MongoDB are unavailable

**Steps:**
1. Keep Redis stopped.
2. Stop MongoDB using:
   ```bash
   docker compose stop mongo
   ```
3. Run the search again.

**Expected result:**

The cache lookup fails because Redis is unavailable. The application then attempts to retrieve the journeys from MongoDB, but MongoDB is also unavailable.

Instead of returning an empty list (`[]`), the application throws an `InvalidOperationException` indicating that the search failed.

**Output:**
```text
Cache unavailable
Search error
Unhandled exception. System.InvalidOperationException:
Search error: A timeout occurred after 1999ms selecting a server...
```

### Restore the services 
To restore the services:
    ```bash
    docker compose start redis mongo
    ```
After restoring the services, both the cache through Redis and the database through MongoDB is available again, and it works as expected.

## 7. Send several searches at once
1. Delete the exact morning key.
2. Add a temporary delay of about 200 milliseconds immediately before the MongoDB query.
```csharp
    await Task.Delay(200);
    journeys = await mongoJourneySearch.Fetch(request);
```
3. Send ten concurrent requests for the same journey.
```csharp
    var results = await Task.WhenAll(
   Enumerable.Range(0, 10)
   .Select(_ => CachedJourneySearch.Fetch(request, cache, source))
   );
```
4. Count the actual MongoDB calls.
**Output:**
```text
MongoDB calls: 10
```
5. Run the same batch again before the cache expires.
```text
MongoDB calls: 0
```
6. Compare the call counts.
The first batch of requests resulted in 10 MongoDB calls because each request was processed concurrently, and the cache was empty at the time. Each request independently checked the cache, found it empty, and proceeded to query MongoDB.
The second batch of requests resulted in 0 MongoDB calls because the cache was populated by the first batch, and all subsequent requests hit the cache instead of querying MongoDB.
7. Remove the artificial delay.

Why can the first batch query MongoDB more than once? Explain what the requests might be doing at the same time.

The first batch can query MongoDB multiple times because all ten requests execute concurrently.

When they arrive at approximately the same time:
1. All ten requests check Redis for the journey.
2. Redis returns a cache miss for all ten because the cache is initially empty.
3. All ten requests continue to the MongoDB query.
4. The first request has not yet finished querying MongoDB and caching its result before the other requests also start querying.
5. All ten requests retrieve the same data and attempt to cache it in Redis.

## 8. Try a seat counter

## 9. Decide what belongs in Redis
