using System.Text.Json;
using StackExchange.Redis;

namespace CacheLab;

public static class CachedJourneySearch
{
    
    public record CacheSearch(int SchemaVersion, DateTime CatchedAtUtc, List<Journey> Items);
    
    public static async Task<List<Journey>> Fetch(SearchRequest request, IDatabase cache, MongoJourneySearch mongoJourneySearch)
    {
        var cacheKey = BuildCacheKey.Build(request);

        try
        {
            // Get the cached Redis value
            var cached = await cache.StringGetAsync(cacheKey);

            if (!cached.IsNullOrEmpty)
            {
                try
                {
                    var deserializedCacheSearch = JsonSerializer.Deserialize<CacheSearch>(cached.ToString());
                    
                    bool isValid = deserializedCacheSearch != null && deserializedCacheSearch.SchemaVersion == 2 && deserializedCacheSearch.CatchedAtUtc >= DateTime.UtcNow.AddSeconds(-20) && deserializedCacheSearch.Items != null;
                    
                    if (isValid)
                    {
                        // Cache hit
                        Console.WriteLine("Cache hit for key: " + cacheKey);
                        return deserializedCacheSearch.Items;
                    }
                    
                    Console.WriteLine("Invalid cache for key: " + cacheKey);
                    
                }
                catch (JsonException)
                {
                    Console.WriteLine("Invalid JSON in cache for key: " + cacheKey);
                }
            }
        }
        catch (RedisException)
        {
            Console.WriteLine("Cache unavailable");
        }
        
        List<Journey> journeys;

        try
        {
            // Cache miss or unavailable: search MongoDB
            //await Task.Delay(200);
            journeys = await mongoJourneySearch.Fetch(request);
        }
        catch (Exception e)
        {
            Console.WriteLine("Search error");
            throw new InvalidOperationException($"Search error: {e.Message}", e);
        }

        // Try saving the result in Redis
        try
        {
            var cacheSearch = new CacheSearch(
                2,
                DateTime.UtcNow,
                journeys
            );

            var json = JsonSerializer.Serialize(cacheSearch);

            await cache.StringSetAsync(
                cacheKey,
                json,
                TimeSpan.FromSeconds(20)
            );

            Console.WriteLine("Cached successfully");
        }
        catch (RedisException)
        {
            Console.WriteLine("Cache unavailable");
        }

        // Return MongoDB result even if Redis write failed
        return journeys;
    }
}
