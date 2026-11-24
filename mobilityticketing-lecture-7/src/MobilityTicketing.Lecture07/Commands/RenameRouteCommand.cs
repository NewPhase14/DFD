using MobilityTicketing.Lecture07.Contracts;
using MobilityTicketing.Lecture07.Data;

namespace MobilityTicketing.Lecture07.Commands;

public static class RenameRouteCommand
{
    public static async Task<RenameResult> ExecuteAsync(
        string connection,
        string routeId,
        string name,
        CancellationToken ct = default)
    {
        // 1. Validate the route ID.
        DatabaseSession.RequireText(routeId, nameof(routeId));

        // 2. Trim and validate the new name.
        DatabaseSession.RequireText(name, nameof(name));
        name = name.Trim();

        return await DatabaseSession.WriteAsync(
            connection,
            $"rename-route:{routeId}",
            async db =>
            {
                // 3. Find the route.
                var route = await db.Routes.FindAsync(
                    [routeId],
                    ct);
                
                if (route is null)
                    return RenameResult.NotFound;

                // 4. Update the route name.
                route.Name = name;

                return RenameResult.Renamed;
            },
            ct);
    }
}