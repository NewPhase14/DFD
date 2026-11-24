using MobilityTicketing.Lecture07.Contracts;
using Xunit;

namespace MobilityTicketing.Lecture07.Tests;

[Trait("Category", "Student")]
public class StudentTests : Fixture
{
    // Add four tests, including a failure or concurrency case.
    // Fixture resets the test database before each test.
    
    [Fact]
    public async Task CancelTrip_ExistingTrip_ReturnsCancelled()
    {
        var app = new StudentApplication(Connection);

        var result = await app.CancelTripAsync("T102");

        Assert.Equal(CancelResult.Cancelled, result);
    }

    [Fact]
    public async Task CancelTrip_NonExistingTrip_ReturnsNotFound()
    {
        var app = new StudentApplication(Connection);

        var result = await app.CancelTripAsync("UNKNOWN");

        Assert.Equal(CancelResult.NotFound, result);
    }

    [Fact]
    public async Task BookTrip_ExistingTrip_ReturnsBooked()
    {
        var app = new StudentApplication(Connection);

        var result = await app.BookTripAsync("T201", "student-test-1");

        Assert.Equal(BookingStatus.Booked, result.Status);
        Assert.NotNull(result.Receipt);
    }

    [Fact]
    public async Task BookTrip_CancelledTrip_ReturnsCancelled()
    {
        var app = new StudentApplication(Connection);

        await app.CancelTripAsync("T102");

        var result = await app.BookTripAsync("T102", "student-test-2");

        Assert.Equal(BookingStatus.Cancelled, result.Status);
        Assert.Null(result.Receipt);
    }
    
}
