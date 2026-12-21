using Datapoint.Apiary.Cluster.Routes;
using Microsoft.AspNetCore.Http;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ChallengeResponse(ChallengeTokens challenges, ProtectionPages pages, Route route, Func<HttpContext, ProtectionOutcome, string> record) : IResult
{
    private const int MaximumForm = 2048;

    public async Task ExecuteAsync(HttpContext httpContext)
    {
        var request = httpContext.Request;
        var address = httpContext.Connection.RemoteIpAddress;
        if (!request.HasFormContentType || request.ContentLength is not (> 0 and <= MaximumForm))
        {
            await pages.Challenge(httpContext, route, challenges.Issue(route.Host, address), tooSoon: false).ExecuteAsync(httpContext);
            return;
        }

        var form = await request.ReadFormAsync(httpContext.RequestAborted);
        var answer = challenges.Check(form["token"].ToString(), form["answer"].ToString(), route.Host, address);
        if (answer is not ChallengeAnswer.Passed)
        {
            await pages.Challenge(httpContext, route, challenges.Issue(route.Host, address), answer is ChallengeAnswer.TooSoon).ExecuteAsync(httpContext);
            return;
        }

        record(httpContext, ProtectionOutcome.Allowed);
        httpContext.Response.Cookies.Append(ChallengeTokens.CookieName(request.IsHttps), challenges.Pass(route.Host, address), new CookieOptions
        {
            HttpOnly = true,
            Secure = request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = ChallengeTokens.PassLifetime,
        });
        httpContext.Response.StatusCode = StatusCodes.Status303SeeOther;
        httpContext.Response.Headers.Location = SafeReturn(form["return"].ToString(), route.Path);
    }

    public static string SafeReturn(string target, string fallback) =>
        target.StartsWith('/') && !target.StartsWith("//", StringComparison.Ordinal) && !target.Contains('\\') && !target.Contains(ChallengeTokens.Marker, StringComparison.Ordinal)
            ? target
            : fallback;
}
