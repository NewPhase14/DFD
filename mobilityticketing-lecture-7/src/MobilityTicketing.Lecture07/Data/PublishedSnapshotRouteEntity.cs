namespace MobilityTicketing.Lecture07.Data;

public class PublishedSnapshotRouteEntity
{
    public string SnapshotId { get; set; } = "";
    public string RouteId { get; set; } = "";
    public string RouteName { get; set; } = "";
    public int ScheduledTripCount { get; set; }
    public DateTime? NextDepartureUtc { get; set; }

    public virtual PublishedSnapshotEntity Snapshot { get; set; } = null!;
}