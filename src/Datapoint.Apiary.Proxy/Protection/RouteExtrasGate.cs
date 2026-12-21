using System.Net;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Proxy.Pages;
using Microsoft.AspNetCore.Http;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class RouteExtrasGate(PublicPages publicPages)
{
    public IResult? Check(HttpContext context, Route route, RoutePlan plan, ProtectionSnapshot snapshot, IPAddress? address)
    {
        var extras = plan.Extras;
        if (extras.Paths is { Count: > 0 } paths && !Allowed(paths, context.Request.Path.Value ?? "/"))
        {
            return publicPages.NotFound();
        }

        return extras.Datacenter && snapshot.Datacenters.Contains(address) ? publicPages.Forbidden() : null;
    }

    private static bool Allowed(IReadOnlyList<string> paths, string path)
    {
        foreach (var allowed in paths)
        {
            if (allowed.EndsWith('/') ? path.StartsWith(allowed, StringComparison.Ordinal) || path == allowed.TrimEnd('/') : path == allowed || path.StartsWith(allowed + "/", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
