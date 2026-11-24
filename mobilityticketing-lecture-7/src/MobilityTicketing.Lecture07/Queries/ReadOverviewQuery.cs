using Microsoft.EntityFrameworkCore;
using MobilityTicketing.Lecture07.Contracts;
using MobilityTicketing.Lecture07.Data;

namespace MobilityTicketing.Lecture07.Queries;

public class ReadOverviewQuery
{
    public static async Task<List<RouteOverviewDto>> ExecuteAsync(
        LectureDbContext db,
        TimeWindow window,
        CancellationToken ct = default)
    {
        // 1. Validate the time window.
        window.Validate();

        // 2. Query the database for routes and their scheduled trips within the specified time window.
        return await db.Routes
            .OrderBy(route => route.Id)
            .Select(route => new RouteOverviewDto(
                route.Id,
                route.Name,

                // 3. Count the number of scheduled trips within the time window.
                route.Trips.Count(trip =>
                    trip.Status == "Scheduled" &&
                    trip.DepartureUtc >= window.FromUtc &&
                    trip.DepartureUtc < window.ToUtc),

                // 4. Find the earliest departure time of scheduled trips within the time window.
                route.Trips
                    .Where(trip =>
                        trip.Status == "Scheduled" &&
                        trip.DepartureUtc >= window.FromUtc &&
                        trip.DepartureUtc < window.ToUtc)
                    .Select(trip => (DateTime?)trip.DepartureUtc)
                    .Min()
            ))
            .ToListAsync(ct);
    }
    
}