# Query optimization notes

Use the `Execution Time` from each of the five measured plans. Sort the five values to find the median. Record the smallest and largest as the range.

| Route | Query / active index | Median ms | Range ms | Scan / filter / sort observation | Top-node shared hit / read buffers | Check passes? |
| --- | --- | --- | --- | --- | --- | --- |
| R-7 | Baseline / primary key only | 6.708ms | 6.676ms - 7.284ms | It scans 120008 rows, discarded 119970 rows and after filtering keeps 38 row | 1007 | Yes |
| R-7 | Rewrite / primary key only | 5.761ms | 5.711ms - 5.810ms | It scans 120008 rows, discarded 119970 rows and after filtering keeps 38 row | 1007 | Yes |
| R-7 | Rewrite / route-only index | 1.165ms | 1.041ms - 1.192ms | It scans 3,337 rows, discarded 3,299 rows and after filtering keeps 38 row | 1011 | Yes |
| R-7 | Rewrite / chosen index | 0.031ms | 0.030ms - 0.038ms | Returns the limit directly | 4 | Yes |
| R-0 | Baseline / primary key only | 12.699ms | 12.589ms - 12.869ms| It scans 120008 rows, discarded 119017 rows and after filtering keeps 991 row | 1007 | Yes |
| R-0 | Rewrite / primary key only | 8.877 ms | 8.877ms - 8.728ms | It scans 120008 rows, discarded 119017 rows and after filtering keeps 991 row   | 1007 | Yes |
| R-0 | Rewrite / route-only index | 8.889ms | 8.805ms - 8.955ms | It scans 120008 rows, discarded 119017 rows and after filtering keeps 991 row | 1007 | Yes |
| R-0 | Rewrite / chosen index | 0.034ms | 0.031ms - 0.059ms | Returns the limit directly | 4 | Yes |

## Keep or remove?

- Index sizes: route-only ___; chosen index ___
- Index to keep:
- One result that supports the decision:
- One alternative rejected, and why:
- What changes when a scheduled departure is inserted, rescheduled or cancelled?
- Your AI prompt:
```text
I am optimizing a PostgreSQL query and would like you to recommend ONE candidate index.

This is my current query:
select id, route_id, scheduled_departure_utc, status
from lab08.trips
where route_id = :'route_id'
  and status = 'Scheduled'
  and scheduled_departure_utc >= (:'query_day'::date::timestamp AT TIME ZONE 'UTC')
  and scheduled_departure_utc < ((:'query_day'::date + 1) AT TIME ZONE 'UTC')
order by scheduled_departure_utc, id
    limit :result_limit;
  
This is my current index:  
CREATE INDEX idx_trips_route_status_departure
    ON lab08.trips (
                    route_id,
                    status,
                    scheduled_departure_utc,
                    id
        );

This is my table definition:
create table lab08.trips (
    id bigint primary key,
    route_id text not null,
    scheduled_departure_utc timestamptz not null,
    status text not null check (status in ('Scheduled', 'Cancelled'))
);
```
- One AI suggestion accepted, changed or rejected, and the check that decided it:

```sql
CREATE INDEX idx_trips_scheduled_route_departure
ON lab08.trips (
    route_id,
    scheduled_departure_utc,
    id
)
WHERE status = 'Scheduled';
```
Why this is interesting:
- Only scheduled trips are stored in the index.
- The index is potentially smaller.
- It supports route filtering.
- It supports the UTC date range.
- It supports the requested ordering.

We rejected the AI suggestion, as the performance was not better than the chosen index. The check confirmed that the query returned the same results, but the execution time was a bit slower.

**Compare the plans**
After each check for the different plans, we can conclude that the outcome was exactly the same

## Partitioning

| Read | Plain-table plan | Partitions actually accessed | Same result? |
| --- | --- | --- | --- |
| October count |  | | |
| Ticket 100 history | | | |

Would you choose monthly partitions for reporting, ticket support, or monthly retention? Refer to the plans.
