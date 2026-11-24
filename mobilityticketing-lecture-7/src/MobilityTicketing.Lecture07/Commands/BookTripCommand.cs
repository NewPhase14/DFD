
using Microsoft.EntityFrameworkCore;
using MobilityTicketing.Lecture07.Contracts;
using MobilityTicketing.Lecture07.Data;

namespace MobilityTicketing.Lecture07.Commands;

public static class BookTripCommand
{
    public static Task<BookingResult> ExecuteAsync(
        string connection,
        string tripId,
        string requestId,
        TimeProvider clock,
        CancellationToken ct = default)
    {
        DatabaseSession.RequireText(tripId, nameof(tripId));
        DatabaseSession.RequireText(requestId, nameof(requestId));

        return DatabaseSession.WriteAsync(
            connection,
            $"booking-request:{requestId}",
            async db =>
            {
                // 1. Check whether this request has already been used.
                var existingBooking = await db.Bookings
                    .SingleOrDefaultAsync(
                        b => b.RequestId == requestId, ct);

                if (existingBooking is not null)
                {
                    // Same request and same trip: idempotent retry.
                    if (existingBooking.TripId == tripId)
                    {
                        return new BookingResult(
                            BookingStatus.AlreadyBooked,
                            new BookingReceipt(
                                existingBooking.RequestId,
                                existingBooking.TripId,
                                existingBooking.BookedAtUtc));
                    }

                    // Same request ID, but a different trip.
                    return new BookingResult(
                        BookingStatus.RequestConflict);
                }

                // 2. Lock the authoritative trip row.
                var trip = await DatabaseSession.LockTripAsync(
                    db, tripId, ct);

                if (trip is null)
                {
                    return new BookingResult(BookingStatus.NotFound);
                }

                // 3. Only scheduled trips can be booked.
                if (trip.Status != "Scheduled")
                {
                    return new BookingResult(BookingStatus.Cancelled);
                }

                // 4. Get the current time from the injected clock.
                // PostgreSQL timestamps have microsecond precision.
                var now = clock.GetUtcNow().UtcDateTime;
                var bookedAtUtc = new DateTime(
                    now.Ticks - now.Ticks % TimeSpan.TicksPerMicrosecond,
                    DateTimeKind.Utc);

                // 5. Create the booking.
                var booking = new Booking
                {
                    RequestId = requestId,
                    TripId = tripId,
                    BookedAtUtc = bookedAtUtc
                };

                db.Bookings.Add(booking);

                return new BookingResult(
                    BookingStatus.Booked,
                    new BookingReceipt(
                        requestId,
                        tripId,
                        bookedAtUtc));
            },
            ct);
    }
}
