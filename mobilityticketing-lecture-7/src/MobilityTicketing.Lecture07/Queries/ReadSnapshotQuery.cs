using Microsoft.EntityFrameworkCore;
using MobilityTicketing.Lecture07.Contracts;
using MobilityTicketing.Lecture07.Data;

namespace MobilityTicketing.Lecture07.Queries;

public static class ReadSnapshotQuery
{
    public static async Task<PublishedSnapshot> ExecuteAsync(
        LectureDbContext db,
        string snapshotId,
        CancellationToken ct = default)
    {
        DatabaseSession.RequireText(snapshotId, nameof(snapshotId));

        var snapshot = await db.Snapshots
            .AsNoTracking()
            .AsSingleQuery()
            .Where(s => s.Id == snapshotId)
            .Select(s => new PublishedSnapshot(
                s.Id,
                new TimeWindow(s.FromUtc, s.ToUtc),
                s.PublishedAtUtc,
                s.Routes
                    .OrderBy(r => r.RouteId)
                    .Select(r => new RouteOverviewDto(
                        r.RouteId,
                        r.RouteName,
                        r.ScheduledTripCount,
                        r.NextDepartureUtc))
                    .ToList()))
            .SingleOrDefaultAsync(ct);

        if (snapshot is null)
        {
            throw new SnapshotNotFoundException(snapshotId);
        }

        return snapshot;
    }
}