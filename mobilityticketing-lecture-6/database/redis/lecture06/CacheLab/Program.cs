using System.Text.Json;
using CacheLab;
using StackExchange.Redis;

var options = ConfigurationOptions.Parse("127.0.0.1:6379");
options.AbortOnConnectFail = false;
options.ConnectTimeout = 500;
options.AsyncTimeout = 500;
options.ConnectRetry = 1;

using var redis = await ConnectionMultiplexer.ConnectAsync(options);
var cache = redis.GetDatabase();

var source = new MongoJourneySearch();
var request = new SearchRequest("CPH", "STOP-NORREPORT", "STOP-AIRPORT",
    DateTimeOffset.Parse("2026-10-02T18:00:00Z"),
    DateTimeOffset.Parse("2026-10-02T19:00:00Z"));

var result = await CachedJourneySearch.Fetch(request, cache, source);
Console.WriteLine(result);
Console.WriteLine($"MongoDB calls: {source.Calls}");
// Next: replace the direct Fetch call with your cached search.

