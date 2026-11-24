namespace MobilityTicketing.Lecture07.Data;

public class PublishedSnapshotEntity
{
    public string Id { get; set; } = "";
    public DateTime FromUtc { get; set; }
    public DateTime ToUtc { get; set; }
    public DateTime PublishedAtUtc { get; set; }

    public virtual ICollection<PublishedSnapshotRouteEntity> Routes { get; set; }
        = new List<PublishedSnapshotRouteEntity>();
}
