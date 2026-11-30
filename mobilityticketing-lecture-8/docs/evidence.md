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
Why this is interesting?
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
| October count |  40889 rows, 765 shared hits, 7.653 ms execution time. | 40889 rows, 261 shared hits, 4.748 ms execution time.| Yes, bot returned 40889 rows.|
| Ticket 100 history | 12 rows, 771 shared hits,  4.069 ms execution time.| 12 rows, 766 shared hits, 3.620 ms execution time.| Yes both returned 12 rows.|

Would you choose monthly partitions for reporting, ticket support, or monthly retention? Refer to the plans.

We would choose monthly partitioning primarily for reporting and monthly data retention, but not specifically for ticket support.

- Reporting: Monthly partitioning performs noticeably better for queries that filter by date. The October count returned the same 40,889 rows in both tables, but the partitioned table accessed only the October partition 261 shared buffer hits compared to 765 shared buffer hits for the plain table. Execution time also decreased from 7.653 ms to 4.748 ms. This shows that partition pruning avoids scanning unrelated months.

- Ticket support: The improvement is much smaller when searching for a specific ticket without knowing its date. Both tables returned the same 12 events, and the partitioned table accessed September, October and November 766 shared buffer hits compared to 771 for the plain table. This is because PostgreSQL cannot eliminate partitions without a date condition, so it still has to scan multiple partitions.

