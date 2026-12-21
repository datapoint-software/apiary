using System.Text.Json;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.SingleSignOn;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Proxy.Pages;
using Datapoint.Apiary.Proxy.Protection;
using Datapoint.Apiary.Proxy.Protection.SignIn;
using Datapoint.Apiary.Security.Tokens;
using Datapoint.Apiary.SingleSignOn;

namespace Datapoint.Apiary.Protection;

public sealed partial class RouteSignIn(
    IClusterState cluster,
    SsoCodeExchange exchange,
    SealedTokens tokens,
    PublicPages pages,
    TimeProvider time,
    ILogger<RouteSignIn> logger)
{
    public const string CallbackPath = RouteExtrasGate.SignInPath + "/callback";
    private const string Purpose = "apiary.route-sso-flow";
    private static readonly TimeSpan s_flowLifetime = TimeSpan.FromMinutes(10);

    public static bool Handles(PathString path) =>
        path.Equals(RouteExtrasGate.SignInPath, StringComparison.OrdinalIgnoreCase) || path.Equals(CallbackPath, StringComparison.OrdinalIgnoreCase);

    public Task<IResult> HandleAsync(HttpContext context) =>
        context.Request.Path.Equals(CallbackPath, StringComparison.OrdinalIgnoreCase) ? FinishAsync(context) : StartAsync(context);

    private async Task<IResult> StartAsync(HttpContext context)
    {
        var request = context.Request;
        if (!Guid.TryParse(request.Query["route"].ToString(), out var routeId) || Gated(request, routeId) is not { } gated)
        {
            return pages.NotFound();
        }

        var (route, _) = gated;
        if (!request.IsHttps || cluster.Current.SingleSignOn is not { Enabled: true } settings)
        {
            return pages.SignInUnavailable(route);
        }

        var configuration = await exchange.DiscoverAsync(settings, context.RequestAborted);
        if (configuration?.AuthorizationEndpoint is not { Length: > 0 } endpoint)
        {
            return pages.SignInUnavailable(route);
        }

        var flow = new RouteSignInFlow(route.Id, settings.Issuer, SecretTokens.New(), SecretTokens.New(), SecretTokens.New(), SsoSignIn.SafeNext(request.Query["next"].ToString()), time.GetUtcNow() + s_flowLifetime, request.Query["silent"] == "1");
        var sealedFlow = tokens.Seal(Purpose, JsonSerializer.SerializeToUtf8Bytes(flow, SsoHostJsonContext.Default.RouteSignInFlow));
        context.Response.Cookies.Append(RouteSignInCookie.FlowName, sealedFlow, Cookie(s_flowLifetime));
        context.Response.Headers.CacheControl = "no-store";
        return Results.Redirect(SsoCodeExchange.AuthorizationUrl(endpoint, settings, RedirectUri(request), flow.State, flow.Nonce, flow.Verifier, flow.Silent));
    }

    private async Task<IResult> FinishAsync(HttpContext context)
    {
        var request = context.Request;
        var flow = ReadFlow(context);
        if (flow is null || Gated(request, flow.RouteId) is not { } gated)
        {
            return pages.NotFound();
        }

        var (route, gate) = gated;
        if (request.Query["state"].ToString() != flow.State || cluster.Current.SingleSignOn is not { Enabled: true } settings || settings.Issuer != flow.Issuer)
        {
            return pages.SignInFailed(route);
        }

        return await SignInAsync(context, route, gate, settings, flow);
    }

    private async Task<IResult> SignInAsync(HttpContext context, Cluster.Routes.Route route, SignInGate gate, SsoSettings settings, RouteSignInFlow flow)
    {
        var request = context.Request;
        if (flow.Silent && SsoCodeExchange.NeedsInteraction(request.Query))
        {
            return Results.Redirect($"{RouteExtrasGate.SignInPath}?route={route.Id:N}&next={Uri.EscapeDataString(flow.Next)}");
        }

        if (exchange.IsProviderError(request.Query))
        {
            return pages.SignInFailed(route);
        }

        SsoClaims claims;
        try
        {
            claims = await exchange.ClaimsAsync(settings, flow.Nonce, flow.Verifier, request.Query, RedirectUri(request), context.RequestAborted);
        }
        catch (ActionFailedException failed)
        {
            LogRefused(logger, route.Id, failed.Code);
            return pages.SignInFailed(route);
        }

        if (!RouteSignInCookie.IsMember(gate, claims.Groups))
        {
            LogNotMember(logger, route.Id);
            return pages.SignInRefused(route, claims.Email);
        }

        var now = time.GetUtcNow();
        var identity = new RouteIdentity(route.Host, route.Id, claims.Email, claims.Name, RouteSignInCookie.Kept(gate, claims.Groups), (now + RouteSignInCookie.Lifetime).ToUnixTimeSeconds());
        context.Response.Cookies.Append(RouteSignInCookie.Name(route.Id), RouteSignInCookie.Create(gate, identity), Cookie(RouteSignInCookie.KeptFor));
        context.Response.Headers.CacheControl = "no-store";
        return Results.Redirect(flow.Next);
    }

    private (Cluster.Routes.Route Route, SignInGate Gate)? Gated(HttpRequest request, Guid routeId) =>
        cluster.Current.Routes.TryGetValue(routeId, out var route)
        && string.Equals(route.Host, request.Host.Host, StringComparison.OrdinalIgnoreCase)
        && route.Protection?.Extras.SignIn is { } gate
            ? (route, gate)
            : null;

    private RouteSignInFlow? ReadFlow(HttpContext context)
    {
        var value = context.Request.Cookies[RouteSignInCookie.FlowName];
        context.Response.Cookies.Delete(RouteSignInCookie.FlowName, Cookie(null));
        var payload = string.IsNullOrEmpty(value) ? null : tokens.Open(Purpose, value);
        var flow = payload is null ? null : JsonSerializer.Deserialize(payload, SsoHostJsonContext.Default.RouteSignInFlow);
        return flow is not null && flow.ExpiresAt > time.GetUtcNow() ? flow : null;
    }

    private static string RedirectUri(HttpRequest request) => $"https://{request.Host}{CallbackPath}";

    private static CookieOptions Cookie(TimeSpan? maxAge) => new()
    {
        Path = "/",
        Secure = true,
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        MaxAge = maxAge,
        IsEssential = true,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Signing in to route {RouteId} failed with {Code}")]
    private static partial void LogRefused(ILogger logger, Guid routeId, string code);

    [LoggerMessage(Level = LogLevel.Information, Message = "Someone signed in to route {RouteId} but isn't in any of its groups")]
    private static partial void LogNotMember(ILogger logger, Guid routeId);
}
