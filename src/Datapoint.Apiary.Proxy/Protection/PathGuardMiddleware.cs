using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class PathGuardMiddleware(RequestDelegate next, ProtectionEvents events, ProtectionMetrics metrics)
{
    public Task InvokeAsync(HttpContext context)
    {
        var target = context.Features.Get<IHttpRequestFeature>()?.RawTarget;
        if (target is null || !RequestTargets.IsUnsafePath(target))
        {
            return next(context);
        }

        metrics.Request(ProtectionOutcome.Blocked, "path", null);
        events.Record(ProtectionOutcome.Blocked, "path", null, context.Connection.RemoteIpAddress, context.Request.Method, target, context.Request.Headers.UserAgent.ToString());
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return Task.CompletedTask;
    }
}
