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
Open two database sessions in separate terminals with the following command:
```bash
docker compose exec postgres psql -X -U mobility -d mobility_l09 -v ON_ERROR_STOP=1 -v VERBOSITY=verbose
```
___

# 1. Reproduce the double booking

## 1.1  Follow the unsafe sequence below at READ COMMITTED. Let both sessions read availability before either writes. Finish A, then B.

Session A:
1. run this script in psql for database session A:
```bash
\set trip_id T-LAST
\set request_id unsafe-A
\set passenger_id passenger-A

BEGIN ISOLATION LEVEL READ COMMITTED;
\i /lab/sql/unsafe-read.sql
```

Session B:
2. run this script in psql for database session B:
```bash
\set trip_id T-LAST
\set request_id unsafe-B
\set passenger_id passenger-B

BEGIN ISOLATION LEVEL READ COMMITTED;
\i /lab/sql/unsafe-read.sql
```

3. Run this script in both database sessions. First Commit A, then B:
```bash
\i /lab/sql/unsafe-write.sql

COMMIT;
```

## 1.2 Inspect both tables with ```\i /lab/sql/inspect.sql```. Identify the stale value that B writes back. Explain why two committed bookings can coexist with a reserved-seat count of one.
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
## 1.3 Explain why BEGIN and COMMIT did not prevent this result, and why the counter's CHECK constraint accepted it.
   - BEGIN and COMMIT did not prevent this result because they only ensure atomicity within a single transaction, not consistency across multiple transactions.

___ 

# 2. Use a conditional update

## 2.1 Start A at READ COMMITTED, book T-LAST and leave the transaction open. Start a different booking in B. Predict B's result, then commit A and inspect it. 
   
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

## 2.2 Reset and repeat, rolling back A instead. Inspect both tables after B finishes.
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

## 2.3 Explain which statement makes the capacity decision. Why is reading availability first insufficient? Does a conditional update avoid waiting for another writer? What can a zero-row result tell you, and what can it not distinguish?
- The conditional UPDATE makes teh capacity decision. Reading availability using SELECT is insufficient because two transactions can read the same available seat before either transaction updates the database.
-  No. A conditional update does not avoid waiting. If another transaction is already updating the same trip row, PostgreSQL makes the second transaction wait until the first transaction commits or rolls back.
- A zero-row result means the UPDATE did not find a row satisfying all the conditions, which in our case could be trip ID doesnt exist, trip isn't scheduled, or the trip is fully booked. But we can't distinguish which of these conditions caused the zero-row result without additional information.

---

# 3. Compare explicit locks

Implement and run all three versions below at READ COMMITTED. Acquire the lock before reading availability, then check the trip, change the counter and insert the booking in the same transaction. Repeat the A-commits and A-rolls-back tests for each version.

**Important:**
- Terminal A represents Passenger A.
- Terminal B represents Passenger B.
- Execute commands in the specified order.
- Keep transactions open when instructed.
- Always finish transactions with `COMMIT` or `ROLLBACK`.
- Reset the database between experiments when necessary.

## 3.1. Row Lock – SELECT FOR UPDATE

A row lock prevents other transactions from modifying or exclusively locking the same trip row.

However, transactions can work with different trips simultaneously.

### 3.1.1 Different trips

**Terminal A:**

```sql
BEGIN;

SELECT id
FROM lab09.trips
WHERE id = 'T-LAST'
FOR UPDATE;
```

**Terminal B:**

```sql
BEGIN;

SELECT id
FROM lab09.trips
WHERE id = 'T-OTHER'
FOR UPDATE;
```

Expected result: Both queries finish immediately because they lock different rows.

Finish both transactions:

```sql
ROLLBACK;
```

### 3.1.2 Same trip 

**Terminal A:**

```sql
BEGIN;

SELECT id
FROM lab09.trips
WHERE id = 'T-LAST'
FOR UPDATE;
```

Leave A's transaction open.

**Terminal B:**

```sql
BEGIN;

SELECT id
FROM lab09.trips
WHERE id = 'T-LAST'
FOR UPDATE;
```

Expected result: B waits because A already holds the row lock.

**Terminal A:**

```sql
ROLLBACK;
```

B's query should now finish.

**Terminal B:**

```sql
ROLLBACK;
```

**Conclusion:**

- Same trip: transactions wait for each other.
- Different trips: transactions can execute concurrently.

When trying to book the same trip, session B will wait for session A to finish. When trying to book different trips, both sessions can proceed without waiting.
When the the row is locked by one transaction, it will affect the other passengers that want to book the same trip, but it will not affect passengers that want to book different trips. 


## 3.2 Table Lock – LOCK TABLE

A table lock protects the entire `lab09.trips` table instead of one specific trip.

This means even passengers booking different trips must wait.

### 3.2.1 Demonstrate table-level waiting

**Terminal A:**

```sql
BEGIN;

LOCK TABLE lab09.trips IN EXCLUSIVE MODE;

SELECT *
FROM lab09.trips
WHERE id = 'T-LAST';
```

Leave A's transaction open.

**Terminal B:**

```sql
BEGIN;

LOCK TABLE lab09.trips IN EXCLUSIVE MODE;

SELECT *
FROM lab09.trips
WHERE id = 'T-OTHER';
```

Expected result: B waits.

Even though A and B might want different trips, they both need the same table lock.

**Terminal A:**

```sql
ROLLBACK;
```

B should now acquire the lock.

**Terminal B:**

```sql
ROLLBACK;
```

**Conclusion:**

Compared to row locks, table locks reduce concurrency because unrelated trips block one another. 


## 3.3 Transaction Advisory Lock – pg_advisory_xact_lock

Advisory locks are application-controlled locks.

PostgreSQL does not automatically connect them to rows or tables. The application must consistently acquire the correct lock before reading availability.

### 3.3.1 Advisory lock mapping

Use the required namespace and keys:

| Trip | Namespace | Lock key |
|---|---:|---:|
| T-LAST | 9009 | 1 |
| T-TWO | 9009 | 2 |
| T-CANCELLED | 9009 | 3 |
| T-OTHER | 9009 | 4 |

### 3.3.2 Same trip, same advisory lock

**Terminal A:**

```sql
BEGIN;

SELECT pg_advisory_xact_lock(9009, 1);

SELECT *
FROM lab09.trips
WHERE id = 'T-LAST';
```

Leave A's transaction open.

**Terminal B:**

```sql
BEGIN;

SELECT pg_advisory_xact_lock(9009, 1);

SELECT *
FROM lab09.trips
WHERE id = 'T-LAST';
```

Expected result: B waits because both transactions request the same advisory lock.

**Terminal A:**

```sql
ROLLBACK;
```

B should now acquire the lock.

**Terminal B:**

```sql
ROLLBACK;
```

### 3.3.3 Same trip, only A acquires the advisory lock

**Terminal A:**

```sql
BEGIN;

SELECT pg_advisory_xact_lock(9009, 1);

SELECT *
FROM lab09.trips
WHERE id = 'T-LAST';
```

**Terminal B:**

```sql
BEGIN;

SELECT *
FROM lab09.trips
WHERE id = 'T-LAST';
```

Expected result: Both queries finish immediately, because B does not acquire the advisory lock.

Finish both:

```sql
ROLLBACK;
```

**Conclusion:**

The advisory lock only protects code that acquires it. If B ignores the advisory lock, it can read and write the same trip concurrently with A.

## 3.4 Deadlock Experiment – Row Locks

A deadlock occurs when two transactions wait for each other's locks.

### 3.4.1 Create a deadlock

**Terminal A:**

```sql
BEGIN;

SELECT id
FROM lab09.trips
WHERE id = 'T-LAST'
FOR UPDATE;
```

A now holds the lock on `T-LAST`.

**Terminal B:**

```sql
BEGIN;

SELECT id
FROM lab09.trips
WHERE id = 'T-OTHER'
FOR UPDATE;
```

B now holds the lock on `T-OTHER`.

**Terminal A:**

```sql
SELECT id
FROM lab09.trips
WHERE id = 'T-OTHER'
FOR UPDATE;
```

A waits for B.

**Terminal B:**

```sql
SELECT id
FROM lab09.trips
WHERE id = 'T-LAST'
FOR UPDATE;
```

B waits for A.

Recorded error:

```text
ERROR:  40P01: deadlock detected
DETAIL:  Process 150 waits for ShareLock on transaction 807; blocked by process 94.
Process 94 waits for ShareLock on transaction 808; blocked by process 150.
HINT:  See server log for query details.
CONTEXT:  while locking tuple (0,6) in relation "trips"
LOCATION:  DeadLockReport, deadlock.c:1130
```

PostgreSQL automatically aborts one of the transactions.

Run in both terminals:

```sql
ROLLBACK;
```

### 3.4.2 Repeat using the same lock order

Always acquire `T-LAST` before `T-OTHER`.

**Terminal A:**

```sql
BEGIN;

SELECT id
FROM lab09.trips
WHERE id = 'T-LAST'
FOR UPDATE;
```

**Terminal B:**

```sql
BEGIN;

SELECT id
FROM lab09.trips
WHERE id = 'T-LAST'
FOR UPDATE;
```

B waits.

**Terminal A:**

```sql
SELECT id
FROM lab09.trips
WHERE id = 'T-OTHER'
FOR UPDATE;

COMMIT;
```

B now continues.

**Terminal B:**

```sql
SELECT id
FROM lab09.trips
WHERE id = 'T-OTHER'
FOR UPDATE;

COMMIT;
```

Expected result: No deadlock.

### 3.4.3 Application handling

When PostgreSQL detects a deadlock, it aborts one transaction with SQLSTATE `40P01`.

The application should:

1. Catch the deadlock exception.
2. Roll back the failed transaction.
3. Retry the entire transaction.
4. Limit the number of retries.

---


# 4. Detect a stale read with an optimistic check

Optimistic concurrency control checks whether a row has changed since it was originally read.

Instead of blindly updating the counter, we add an extra condition:

```sql
AND reserved_seats = :seen_reserved
```

This ensures that the value in the database still matches the value we originally read.

If another transaction has already changed `reserved_seats`, our UPDATE affects zero rows.

## 4.1 Use T-TWO. Let A and B both read the same count before either writes. Commit A, then let B attempt its update.

We use `T-TWO`, which has a capacity of 2.

First, reset the database:

```bash
docker compose exec -T postgres bash /lab/run.sh reset
```

Open two PostgreSQL sessions in separate terminals:

```bash
docker compose exec postgres psql -X -U mobility -d mobility_l09 -v ON_ERROR_STOP=1 -v VERBOSITY=verbose
```

### Session A – Read availability

```sql
BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT reserved_seats AS seen_reserved
FROM lab09.trips
WHERE id = 'T-TWO' \gset

\echo A read reserved_seats=:seen_reserved
```

Expected result:

```text
A read reserved_seats=0
```

### Session B – Read availability

Before A updates anything, execute the same query in B:

```sql
BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT reserved_seats AS seen_reserved
FROM lab09.trips
WHERE id = 'T-TWO' \gset

\echo B read reserved_seats=:seen_reserved
```

Expected result:

```text
B read reserved_seats=0
```

Both transactions have now read the same value.

### Session A – Update and commit

In Session A:

```sql
UPDATE lab09.trips
SET reserved_seats = reserved_seats + 1
WHERE id = 'T-TWO'
  AND status = 'Scheduled'
  AND reserved_seats = :seen_reserved
  AND reserved_seats < capacity
RETURNING reserved_seats;
```

Expected result:

```text
 reserved_seats
----------------
              1
```

Commit A:

```sql
COMMIT;
```

### Session B – Attempt the stale update

In Session B, execute:

```sql
UPDATE lab09.trips
SET reserved_seats = reserved_seats + 1
WHERE id = 'T-TWO'
  AND status = 'Scheduled'
  AND reserved_seats = :seen_reserved
  AND reserved_seats < capacity
RETURNING reserved_seats;
```

Expected result:

```text
(0 rows)
```

B originally read `reserved_seats = 0`. However, A has already committed an update, meaning the current value is now `1`.

The condition `reserved_seats = 0` is no longer satisfied.

Therefore, PostgreSQL refuses to update the row.

## 4.2 If B updates zero rows, roll back its attempt, read again in a new transaction and retry. Is there still a seat? Explain why a failed optimistic check does not necessarily mean that the trip is full.

### Session B – Roll back and read again

B must roll back its transaction and start a new one:

```sql
ROLLBACK;
```

Start a new transaction and read the latest value:

```sql
BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT reserved_seats AS seen_reserved
FROM lab09.trips
WHERE id = 'T-TWO' \gset

\echo New reserved_seats=:seen_reserved
```

Expected result:

```text
New reserved_seats=1
```

### Session B – Retry the update

Now retry the update using the latest value:

```sql
UPDATE lab09.trips
SET reserved_seats = reserved_seats + 1
WHERE id = 'T-TWO'
  AND status = 'Scheduled'
  AND reserved_seats = :seen_reserved
  AND reserved_seats < capacity
RETURNING reserved_seats;
```

Expected result:

```text
 reserved_seats
----------------
              2
```

Commit:

```sql
COMMIT;
```

### Explanation

Yes, there is still one available seat.

The first update failed because B was using a stale value (`reserved_seats = 0`), not because the trip was full.

After rolling back and reading the latest value, B sees that `reserved_seats = 1` and the capacity is still 2.

Therefore, B can successfully retry the update and reserve the second seat.

A failed optimistic check does not necessarily mean that the trip is full. It only means that the value has changed since it was originally read.

## 4.3 Repeat on T-LAST, including a run where A rolls back. Compare waiting and retries with the conditional-update version. Do not assume that an optimistic check means the database takes no locks.

We now use `T-LAST`, which has a capacity of 1.

First, reset the database:

```bash
docker compose exec -T postgres bash /lab/run.sh reset
```

### Test A – A commits

Both sessions start a transaction and read availability before either writes.

**Session A:**

```sql
BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT reserved_seats AS seen_reserved
FROM lab09.trips
WHERE id = 'T-LAST' \gset
```

**Session B:**

```sql
BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT reserved_seats AS seen_reserved
FROM lab09.trips
WHERE id = 'T-LAST' \gset
```

Both sessions read `reserved_seats = 0`.

**Session A – Update and commit:**

```sql
UPDATE lab09.trips
SET reserved_seats = reserved_seats + 1
WHERE id = 'T-LAST'
  AND status = 'Scheduled'
  AND reserved_seats = :seen_reserved
  AND reserved_seats < capacity
RETURNING reserved_seats;

COMMIT;
```

**Session B – Attempt the update:**

```sql
UPDATE lab09.trips
SET reserved_seats = reserved_seats + 1
WHERE id = 'T-LAST'
  AND status = 'Scheduled'
  AND reserved_seats = :seen_reserved
  AND reserved_seats < capacity
RETURNING reserved_seats;
```

Expected result:

```text
(0 rows)
```

B must roll back and retry in a new transaction:

```sql
ROLLBACK;

BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT reserved_seats
FROM lab09.trips
WHERE id = 'T-LAST';
```

Expected result:

```text
reserved_seats
---------------
             1
```

There are no available seats because the capacity is 1.

Any retry of the update will therefore affect zero rows.

Finish the transaction:

```sql
ROLLBACK;
```

### Test B – A rolls back

Reset the database again:

```bash
docker compose exec -T postgres bash /lab/run.sh reset
```

Both sessions read the same initial value.

**Session A:**

```sql
BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT reserved_seats AS seen_reserved
FROM lab09.trips
WHERE id = 'T-LAST' \gset
```

**Session B:**

```sql
BEGIN ISOLATION LEVEL READ COMMITTED;

SELECT reserved_seats AS seen_reserved
FROM lab09.trips
WHERE id = 'T-LAST' \gset
```

Both sessions have read `reserved_seats = 0`.

**Session A – Update but keep the transaction open:**

```sql
UPDATE lab09.trips
SET reserved_seats = reserved_seats + 1
WHERE id = 'T-LAST'
  AND status = 'Scheduled'
  AND reserved_seats = :seen_reserved
  AND reserved_seats < capacity
RETURNING reserved_seats;
```

A has updated the counter but has not committed.

**Session B – Attempt the update:**

```sql
UPDATE lab09.trips
SET reserved_seats = reserved_seats + 1
WHERE id = 'T-LAST'
  AND status = 'Scheduled'
  AND reserved_seats = :seen_reserved
  AND reserved_seats < capacity
RETURNING reserved_seats;
```

Expected behaviour: B waits because A currently holds a row lock.

**Session A – Roll back:**

```sql
ROLLBACK;
```

After A rolls back, B can continue.

Expected result in B:

```text
 reserved_seats
----------------
              1
```

B successfully updates the counter because A's changes were rolled back and the original value is still 0.

Commit B:

```sql
COMMIT;
```

The optimistic check and conditional update both use a conditional UPDATE to protect the capacity counter.

However, optimistic checking also compares the current value with the value originally read.

- When A commits, B must wait if A is still holding the row lock. After A commits, B's stale-value condition fails.
- When A rolls back, B can continue because the original value is still valid.
- With `T-TWO`, B must retry after a stale-value failure even though there is still an available seat.
- With `T-LAST`, B cannot successfully retry after A commits because the trip is full.
- Both approaches can involve waiting for another transaction. Optimistic concurrency does not mean that PostgreSQL takes no locks.

**Conclusion:**

Optimistic concurrency control detects stale reads by comparing the originally observed value with the current database value.

If the values differ, the update affects zero rows and the transaction must retry if appropriate.

A failed optimistic check does not automatically mean that the trip is full. It can simply mean that another transaction modified the row first.

PostgreSQL still uses row-level locking during UPDATE operations, meaning transactions can wait for each other even when using optimistic concurrency control.


# 5. Compare isolation levels

## 5.1 Reset and repeat the original unsafe read-then-write sequence with REPEATABLE READ in both sessions. Make both reads happen before A writes. Commit A, then finish B. Save the error and SQLSTATE.

Reset the database with the following command:
```bash
docker compose exec -T postgres bash /lab/run.sh reset
```

Open two database sessions in separate terminals with the following command:
```bash
docker compose exec postgres psql -X -U mobility -d mobility_l09 -v ON_ERROR_STOP=1 -v VERBOSITY=verbose
```

Session A:
1. run this script in psql for database session A:
```bash
\set trip_id T-LAST
\set request_id unsafe-A
\set passenger_id passenger-A

BEGIN ISOLATION LEVEL REPEATABLE READ;
\i /lab/sql/unsafe-read.sql
```

Session B:
2. run this script in psql for database session B:
```bash
\set trip_id T-LAST
\set request_id unsafe-B
\set passenger_id passenger-B

BEGIN ISOLATION LEVEL REPEATABLE READ;
\i /lab/sql/unsafe-read.sql
```

3. Run this script in both database sessions. First Commit A, then B:
```bash
\i /lab/sql/unsafe-write.sql

COMMIT;
```

Recorded error in session B:
```text
psql:/lab/sql/unsafe-write.sql:6: ERROR:  40001: could not serialize access due to concurrent update
LOCATION:  ExecUpdate, nodeModifyTable.c:2423
```


## 5.2 Roll back B's failed transaction. Start a new transaction and repeat the availability check before deciding whether to book. Explain why retrying only the failed statement with the old value is insufficient.

After rolling back B's failed transaction, and repeated the same query in session B. Then it shows how the REPEATABLE READ prevents the lost-update problem by detecting concurrent modifications and aborting one of the conflicting transactions with SQLSTATE 40001.

Recorded output in session B:
```text
The read found no available seat. No booking was written.
```

## 5.3 Reset and run the same experiment with SERIALIZABLE in both sessions. Record the result and demonstrate a retry of the whole transaction.

Session A:
1. run this script in psql for database session A:
```bash
\set trip_id T-LAST
\set request_id unsafe-A
\set passenger_id passenger-A

BEGIN ISOLATION LEVEL SERIALIZABLE;
\i /lab/sql/unsafe-read.sql
```

Session B:
2. run this script in psql for database session B:
```bash
\set trip_id T-LAST
\set request_id unsafe-B
\set passenger_id passenger-B

BEGIN ISOLATION LEVEL SERIALIZABLE;
\i /lab/sql/unsafe-read.sql
```

3. Run this script in both database sessions. First Commit A, then B:
```bash
\i /lab/sql/unsafe-write.sql

COMMIT;
```

Recorded error in session B:
```text
psql:/lab/sql/unsafe-write.sql:6: ERROR:  40001: could not serialize access due to concurrent update
LOCATION:  ExecUpdate, nodeModifyTable.c:2423
```

## 5.4 Explain why these two tests may look alike even though the isolation levels offer different guarantees. Use the PostgreSQL isolation documentation to identify an anomaly still possible under Repeatable Read. Does protecting this shared counter prove that all multi-row business rules are safe?

The two experiments look similar because both REPEATABLE READ and SERIALIZABLE detect concurrent updates to the same row. When Session A commits its update, Session B receives a serialization error with SQLSTATE 40001.

Both isolation levels provide different guarantees.

**REPEATABLE READ** provides a consistent snapshot throughout the transaction and prevents non-repeatable reads in PostgreSQL. It also detects concurrent updates to the same row.

**SERIALIZABLE** provides stronger guarantees. It monitors read/write dependencies between concurrent transactions and prevents execution patterns that could not occur if the transactions were executed one after another. It can therefore abort transactions that REPEATABLE READ would allow to commit.

### An anomaly possible under REPEATABLE READ:

**Write Skew**: Two transactions read the same data and make decisions based on that data, but when they commit, they violate a business rule that would not have been violated if the transactions were executed under Serializable.

# 6. Handle repeated requests

## 6.1 Commit a booking on T-LAST, then repeat the same request ID and details. Return the original booking ID although the trip is now full.

Run this twice in the same session:
```sql 
BEGIN;

SELECT lab09.book(
    'repeat-last',
    'passenger-A',
    'T-LAST'
) AS booking_id;

COMMIT;
```

Returned output:
```text 
    booking_id 
------------------
        1
```

## 6.2 Use the repeated-request sequence below to send the same request concurrently from both sessions against T-TWO. Check for one booking and one reserved seat. Repeat with A rolling back before B finishes.

Run this in session A, then the same in session B:
```sql 
BEGIN ISOLATION LEVEL READ COMMITTED;
      
SELECT lab09.book('repeat-A', 'passenger-A', 'T-TWO');
```

Then commit A. Once B's call returns then compare the results in both sessions:
```sql
COMMIT;
```

Returned output in both sessions:
```text 
 book 
------
   1
```

Then do the same, but instead of committing A, roll it back before B finishes. Once B's call returns then compare the results in both sessions:

Output in session A:
```text 
 book
------
   1
```

Output in session B:
```text
 book 
------
   2
```

## 6.3 Reuse a successful request ID with a different passenger, then a different trip. Reject both without changing the original booking or either counter.

### Different passenger
Run this in the database session:
```sql 
BEGIN ISOLATION LEVEL READ COMMITTED;
      
SELECT lab09.book('repeat-A', 'passenger-B', 'T-TWO');
```

Recorded output:
```text
ERROR:  P0001: Request ID repeat-A already exists with different details
CONTEXT:  PL/pgSQL function lab09.book(text,text,text) line 17 at RAISE
LOCATION:  exec_stmt_raise, pl_exec.c:3913
```

### Different trip
Run this in the database session:
```sql 
BEGIN ISOLATION LEVEL READ COMMITTED;
      
SELECT lab09.book('repeat-A', 'passenger-A', 'T-LAST');
```

Recorded output:
```text
ERROR:  P0001: Request ID repeat-A already exists with different details
CONTEXT:  PL/pgSQL function lab09.book(text,text,text) line 17 at RAISE
LOCATION:  exec_stmt_raise, pl_exec.c:3913
```

## 6.4 Run the supplied checks, including full, cancelled and missing trips and rollback after the function has returned an ID.

Run the following command, to check the implementation:
```bash
docker compose exec -T postgres bash /lab/run.sh check
```

Returned output:
```text
Checking the booking function in one session. Concurrent cases are in README.md.
BEGIN
SET
TRUNCATE TABLE
UPDATE 4
CREATE FUNCTION
DO
ROLLBACK
Single-session checks passed. Existing experiment data was restored.
```
