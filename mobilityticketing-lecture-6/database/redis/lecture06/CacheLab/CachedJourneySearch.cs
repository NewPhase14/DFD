using StackExchange.Redis;

namespace CacheLab;

public static class CachedJourneySearch
{
    
    public record CacheSearch(int SchemaVersion, DateTime CatchedAtUtc, List<Journey> Items);
    
    public static async Task<List<Journey>> Fetch(SearchRequest request, IDatabase cache, MongoJourneySearch mongoJourneySearch)
    {
        //TODO: Check invalid cached values
        //TODO: Handle connection failures
        var cacheKey = BuildCacheKey.Build(request);
        
        var cached = await cache.StringGetAsync(cacheKey);
        
        if (cached.IsNullOrEmpty)
        {
            Console.WriteLine("Cache miss for key: " + cacheKey);
            var journeys = await mongoJourneySearch.Fetch(request);
            var cacheSearch = new CacheSearch(2, DateTime.UtcNow, journeys);
            var json = System.Text.Json.JsonSerializer.Serialize(cacheSearch);
            await cache.StringSetAsync(cacheKey, json, TimeSpan.FromSeconds(20));
            
            Console.WriteLine("Cached: " + json);
            
            return journeys;
        }

        Console.WriteLine("Cache hit for key: " + cacheKey);
        
        return System.Text.Json.JsonSerializer.Deserialize<CacheSearch>(cached).Items;
        
    }
}