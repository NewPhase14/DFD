namespace CacheLab;

public static class BuildCacheKey
{
    public static String Build(SearchRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.CityId) || 
            string.IsNullOrWhiteSpace(request.FromStopId) || 
            string.IsNullOrWhiteSpace(request.ToStopId))
        {
            throw new ArgumentException("City, from destination, and stop destination IDs are required.");
        }

        if (request.End <= request.Start)
        {
            throw new ArgumentException("End time must be after start time.");
        }
        
        static string Part(string value) => Uri.EscapeDataString(value);

        static string Instant(DateTimeOffset value) =>
            value.UtcDateTime.ToString(
                "O",
                System.Globalization.CultureInfo.InvariantCulture);
        
        
        return string.Join(':',
            "search",
            "v2",
            "LAB06",
            Part(request.CityId),
            Part(request.FromStopId),
            Part(request.ToStopId),
            Part(Instant(request.Start)),
            Part(Instant(request.End)));
    }
}