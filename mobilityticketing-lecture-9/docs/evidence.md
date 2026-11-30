# Before you start
## Start
```bash
docker compose up -d --wait postgres
docker compose exec -T postgres bash /lab/run.sh reset
```
## Commands
```bash
docker compose exec -T postgres bash /lab/run.sh load
docker compose exec -T postgres bash /lab/run.sh inspect
docker compose exec -T postgres bash /lab/run.sh check
```
## Open a database session
```bash
docker compose exec postgres psql -X -U mobility -d mobility_l09 -v ON_ERROR_STOP=1 -v VERBOSITY=verbose
```


## Reproduce the double booking
1. Follow the unsafe sequence below at READ COMMITTED. Let both sessions read availability before either writes. Finish A, then B.
```bash
\set trip_id T-LAST
\set request_id unsafe-A
\set passenger_id passenger-A
BEGIN ISOLATION LEVEL READ COMMITTED;
\i /lab/sql/unsafe-read.sql

\set trip_id T-LAST
\set request_id unsafe-B
\set passenger_id passenger-B
BEGIN ISOLATION LEVEL READ COMMITTED;
\i /lab/sql/unsafe-read.sql
```
2. Inspect both tables with ```\i /lab/sql/inspect.sql```. Identify the stale value that B writes back. Explain why two committed bookings can coexist with a reserved-seat count of one.
   - The stale value is the one that B reads from the table before A commits its changes, it's seen_reserved = 0.
```sql
     id      |  status   | capacity | reserved_seats | booking_count | counts_agree 
-------------+-----------+----------+----------------+---------------+--------------
 T-CANCELLED | Cancelled |        1 |              0 |             0 | t
 T-LAST      | Scheduled |        1 |              1 |             2 | f
 T-OTHER     | Scheduled |        2 |              0 |             0 | t
 T-TWO       | Scheduled |        2 |              0 |             0 | t
(4 rows)

 id | request_id | passenger_id | trip_id 
----+------------+--------------+---------
  1 | unsafe-A   | passenger-A  | T-LAST
  2 | unsafe-B   | passenger-B  | T-LAST
```
3. Explain why BEGIN and COMMIT did not prevent this result, and why the counter's CHECK constraint accepted it.
   - BEGIN and COMMIT did not prevent this result because they only ensure atomicity within a single transaction, not consistency across multiple transactions.

## Use a conditional update

1. Start A at READ COMMITTED, book T-LAST and leave the transaction open. Start a different booking in B. Predict B's result, then commit A and inspect it. 
   
Session A:
```sql
BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT lab09.book(
    'request-A',
    'passenger-A',
    'T-LAST'
);
```
Session B:
```sql
BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT lab09.book(
    'request-B',
    'passenger-B',
    'T-LAST'
);
```

- B will fail to book the trip because the conditional update will not find any rows that match the criteria.

2. Reset and repeat, rolling back A instead. Inspect both tables after B finishes.
```sql
     id      |  status   | capacity | reserved_seats | booking_count | counts_agree 
-------------+-----------+----------+----------------+---------------+--------------
 T-CANCELLED | Cancelled |        1 |              0 |             0 | t
 T-LAST      | Scheduled |        1 |              1 |             1 | t
 T-OTHER     | Scheduled |        2 |              0 |             0 | t
 T-TWO       | Scheduled |        2 |              0 |             0 | t
(4 rows)

 id | request_id | passenger_id | trip_id 
----+------------+--------------+---------
  4 | request-B  | passenger-B  | T-LAST
```

3. Explain which statement makes the capacity decision. Why is reading availability first insufficient? Does a conditional update avoid waiting for another writer? What can a zero-row result tell you, and what can it not distinguish?
- The conditional UPDATE makes teh capacity decision. Reading availability using SELECT is insufficient because two transactions can read the same available seat before either transaction updates the database.
-  No. A conditional update does not avoid waiting. If another transaction is already updating the same trip row, PostgreSQL makes the second transaction wait until the first transaction commits or rolls back.
- A zero-row result means the UPDATE did not find a row satisfying all the conditions, which in our case could be trip ID doesnt exist, trip isn't scheduled, or the trip is fully booked. But we can't distinguish which of these conditions caused the zero-row result without additional information.
