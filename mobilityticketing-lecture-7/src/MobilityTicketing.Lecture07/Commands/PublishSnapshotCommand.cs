using MobilityTicketing.Lecture07.Contracts;
using MobilityTicketing.Lecture07.Data;
using MobilityTicketing.Lecture07.Queries;
using Microsoft.EntityFrameworkCore;

namespace MobilityTicketing.Lecture07.Commands;

public static class PublishSnapshotCommand
{
    public static Task<PublishResult> ExecuteAsync(
        string connection,
        string snapshotId,
        TimeWindow window,
        TimeProvider clock,
        ApplicationHooks hooks,
        CancellationToken ct = default)
    {
        // 1. Validate input before accessing the database.
        DatabaseSession.RequireText(snapshotId, nameof(snapshotId));
        window.Validate();

        // 2. Start one transaction and acquire a stable lock for this ID.
        return DatabaseSession.WriteAsync(
            connection,
            $"publish-snapshot:{snapshotId}",
            async db =>
            {
                // 3. Check whether this snapshot ID already exists.
                var existing = await db.Snapshots
                    .SingleOrDefaultAsync(s => s.Id == snapshotId, ct);

                if (existing is not null)
                {
                    // 4. Same ID and same window: idempotent retry.
                    if (existing.FromUtc == window.FromUtc &&
                        existing.ToUtc == window.ToUtc)
                    {
                        return PublishResult.AlreadyPublished;
                    }

                    // 5. Same ID but different window: conflict.
                    throw new SnapshotConflictException(snapshotId);
                }

                // 6. Read the current overview inside this transaction.
                var overview = await ReadOverviewQuery.ExecuteAsync(
                    db,
                    window,
                    ct);

                // 7. Get the publication time from the injected clock.
                // PostgreSQL stores timestamps with microsecond precision.
                var now = clock.GetUtcNow().UtcDateTime;

                var publishedAtUtc = new DateTime(
                    now.Ticks - now.Ticks % TimeSpan.TicksPerMicrosecond,
                    DateTimeKind.Utc);

                // 8. Create the snapshot header.
                var snapshot = new PublishedSnapshotEntity
                {
                    Id = snapshotId,
                    FromUtc = window.FromUtc,
                    ToUtc = window.ToUtc,
                    PublishedAtUtc = publishedAtUtc
                };

                // 9. Copy all displayed route values into the snapshot.
                foreach (var route in overview)
                {
                    snapshot.Routes.Add(new PublishedSnapshotRouteEntity
                    {
                        SnapshotId = snapshotId,
                        RouteId = route.RouteId,
                        RouteName = route.RouteName,
                        ScheduledTripCount = route.ScheduledTripCount,
                        NextDepartureUtc = route.NextDepartureUtc
                    });
                }

                db.Snapshots.Add(snapshot);

                return PublishResult.Published;
            },
            ct,
            hooks.BeforePublishCommit);
    }
}