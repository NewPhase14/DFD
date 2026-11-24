# MobilityTicketing: Lecture 5 - starter

Add MongoDB support for journey search. You need Docker Desktop with Compose. Start both databases from this directory:

```bash
docker compose up -d
docker compose ps
```

PostgreSQL is available at `localhost:5432` (database, user, and password: `mobility`). MongoDB is available at `localhost:27017`. MongoDB setup and query templates are in `database/mongodb/lecture05/`.

Stop the databases:

```bash
docker compose down
```


## 1. Start MongoDB

```bash
docker compose up -d --wait mongo
```

**Load the test data**

Run: 

```bash
docker compose exec -T mongo \
  mongosh --quiet --file /scripts/lecture05/setup.js
```

This should return the following:
```Text
{
  fixtureDocuments: 6,
  alternativeDocuments: 0
}
```

**Check the schema validator** 

Validation test cases: 

1. Take a valid document and replace one departureUtc value with a string

```js
invalid.departures[0].departureUtc = "INVALID-STRING";
```

2. Set available seats to a negative number

```js
invalid.departures[0].availableSeats = -1;
```

Both inserts should fail with validation error 121.

Run the following command to check the schema validator:

```bash
docker compose exec -T mongo mongosh --quiet --file /scripts/lecture05/validation.js
```

Expected output: 
```text
Validation error caught: code 121
```


## 2. Implement journey search

Use the following command to run the journey search:
```bash
docker compose exec -T mongo mongosh --quiet --file /scripts/lecture05/search.js
```

**Search decisions**
We have used ```$elemMatch``` & ```$unwind```to filter the departures array and return only the matching departure. 

**$elemMatch:** finds documents based on conditions inside arrays

**$unwind:** splits an array into documents

**Test cases**
1. Normal search
Expected result:

```text
LAB05-T-OK
```

Actual result:
```json
[
  {
    cityId: 'CPH',
    routeId: 'LINE-M2',
    fromStopId: 'STOP-NORREPORT',
    toStopId: 'STOP-AIRPORT',
    price: Decimal128('36.00'),
    currency: 'DKK',
    tripId: 'LAB05-T-OK',
    departureUtc: ISODate('2026-10-02T06:20:00.000Z'),
    arrivalUtc: ISODate('2026-10-02T06:40:00.000Z'),
    availableSeats: 10
  }
]
```

2. End at 06:20
Expected result:

```text
[]
```

Actual result:
```json
[]
```

3. Start at 06:20
Expected result:

```text
LAB05-T-OK
```

Actual result:
```json
[
  {
    cityId: 'CPH',
    routeId: 'LINE-M2',
    fromStopId: 'STOP-NORREPORT',
    toStopId: 'STOP-AIRPORT',
    price: Decimal128('36.00'),
    currency: 'DKK',
    tripId: 'LAB05-T-OK',
    departureUtc: ISODate('2026-10-02T06:20:00.000Z'),
    arrivalUtc: ISODate('2026-10-02T06:40:00.000Z'),
    availableSeats: 10
  }
]
```

4. Airport to Nørreport (reverse direction)
Expected result:
```text
LAB05-T-E
```

Actual result:
```json
[
  {
    cityId: 'CPH',
    routeId: 'LINE-M2',
    fromStopId: 'STOP-AIRPORT',
    toStopId: 'STOP-NORREPORT',
    price: Decimal128('36.00'),
    currency: 'DKK',
    tripId: 'LAB05-T-E',
    departureUtc: ISODate('2026-10-02T06:30:00.000Z'),
    arrivalUtc: ISODate('2026-10-02T06:50:00.000Z'),
    availableSeats: 10
  }
]
```

5. Same search on 3. October
Expected result:
```text
LAB05-T-F
```

Actual result:
```json
[
  {
    cityId: 'CPH',
    routeId: 'LINE-M2',
    fromStopId: 'STOP-NORREPORT',
    toStopId: 'STOP-AIRPORT',
    price: Decimal128('36.00'),
    currency: 'DKK',
    tripId: 'LAB05-T-F',
    departureUtc: ISODate('2026-10-03T06:20:00.000Z'),
    arrivalUtc: ISODate('2026-10-03T06:40:00.000Z'),
    availableSeats: 10
  }
]
```

6. Destination STOP-NO-MATCH
Expected result:
```text
[]
```

Actual result:
```json
[]
```

## 3. A query that looks right, but isn't

There is an easy mistake to make when querying arrays in MongoDB. Let's reproduce it first.

Use ```search_bug.js``` and run the following command:

```bash
docker compose exec -T mongo mongosh --quiet --file /scripts/lecture05/search_bug.js
```

**Explanation** 

The first query incorrectly matched document B, because MongoDB evaluated the status and departure time conditions against different elements in the departures array.

One departure was Scheduled but outside the time interval, while another was inside the interval but Cancelled.

We fixed this using $elemMatch, which ensures that both conditions must be satisfied by the same departure. After the fix, document B was correctly excluded.


## 4. Updating duplicated data

Use ```updates.js``` and run the following command:

```bash
docker compose exec -T mongo mongosh --quiet --file /scripts/lecture05/updates.js
```

## 5. How large can the document get?

Use ```growth.js``` and run the following command:

```bash
docker compose exec -T mongo mongosh --quiet --file /scripts/lecture05/growth.js
```

Run the script twice, first with 100 departures and then with 1,000 departures. 

**Compare the two sizes** 

With 100 departures, the document size was 12,307 bytes. With 1,000 departures, it increased to 123,007 bytes, approximately 10 times larger.

**Decide how you would limit the growth**

To prevent unlimited growth, I would split documents by date and only store departures within a limited time window, such as the next 14 days.

## 6. Try one departure per document

Use ```alternative.js``` and run the following command:

```bash
docker compose exec -T mongo mongosh --quiet --file /scripts/lecture05/alternative.js
```

**Compare the two models**
The original model stores multiple departures in one document, while the alternative model stores each departure separately.

The alternative model makes searching and updating easier because it does not require $unwind or arrayFilters.

Both models duplicate some trip data, so changes must still be applied to every relevant copy.

I would continue with the alternative model, because it has simpler queries and updates, and avoids documents growing indefinitely as more departures are added.












