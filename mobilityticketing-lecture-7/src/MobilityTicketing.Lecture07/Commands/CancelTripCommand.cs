
using MobilityTicketing.Lecture07.Contracts;
using MobilityTicketing.Lecture07.Data;

namespace MobilityTicketing.Lecture07.Commands;

public static class CancelTripCommand
{
    public static async Task<CancelResult> ExecuteAsync(
        string connection,
        string tripId,
        CancellationToken ct = default)
    {
        // 1. Validate input before accessing the database.
        DatabaseSession.RequireText(tripId, nameof(tripId));

        // 2. Execute the operation inside a transaction.
        return await DatabaseSession.WriteAsync(
            connection,
            $"cancel-trip:{tripId}",
            async db =>
            {
                // 3. Lock the trip row before checking its status.
                var trip = await DatabaseSession.LockTripAsync(
                    db, tripId, ct);

                // 4. Handle missing trips.
                if (trip is null)
                    return CancelResult.NotFound;

                // 5. Handle trips that are already cancelled.
                if (trip.Status == "Cancelled")
                    return CancelResult.AlreadyCancelled;

                // 6. Change the status.
                trip.Status = "Cancelled";

                return CancelResult.Cancelled;
            },
            ct);
    }
}
