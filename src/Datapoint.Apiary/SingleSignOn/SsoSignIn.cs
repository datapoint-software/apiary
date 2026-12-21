using Datapoint.Apiary.Cluster.SingleSignOn;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.SingleSignOn;
using Datapoint.Mediator;

namespace Datapoint.Apiary.SingleSignOn;

public sealed class SsoSignIn(
    IClusterState cluster,
    SsoCodeExchange exchange,
    SsoFlowCookie cookie,
    SsoAssertions assertions,
    IMediator mediator)
{
    public const string CallbackPath = SsoFlowCookie.Path + "/callback";

    public async Task<IResult> StartAsync(HttpContext context, string? next)
    {
        if (cluster.Current.SingleSignOn is not { Enabled: true } settings)
        {
            return Failed(ErrorCodes.SsoOff);
        }

        var configuration = await exchange.DiscoverAsync(settings, context.RequestAborted);
        if (configuration?.AuthorizationEndpoint is not { Length: > 0 } endpoint)
        {
            return Failed(ErrorCodes.SsoFailed);
        }

        var flow = cookie.Start(context, settings.Issuer, SafeNext(next));
        return Results.Redirect(SsoCodeExchange.AuthorizationUrl(endpoint, settings, RedirectUri(context.Request), flow.State, flow.Nonce, flow.Verifier));
    }

    public async Task<IResult> FinishAsync(HttpContext context)
    {
        var flow = cookie.Finish(context);
        var query = context.Request.Query;
        if (flow is null || query["state"].ToString() != flow.State)
        {
            return Failed(ErrorCodes.SsoFailed);
        }

        if (cluster.Current.SingleSignOn is not { Enabled: true } settings || settings.Issuer != flow.Issuer)
        {
            return Failed(ErrorCodes.SsoOff);
        }

        if (exchange.IsProviderError(query))
        {
            return Failed(ErrorCodes.SsoFailed);
        }

        try
        {
            var claims = await exchange.ClaimsAsync(settings, flow.Nonce, flow.Verifier, query, RedirectUri(context.Request), context.RequestAborted);
            return await SignInAsync(settings, claims, flow.Next, context.RequestAborted);
        }
        catch (ActionFailedException failed)
        {
            return Failed(failed.Code);
        }
    }

    public static string SafeNext(string? next) =>
        next is { Length: > 0 and <= 2000 } && next[0] == '/' && !next.StartsWith("//", StringComparison.Ordinal) && next.All(IsSafeInPath)
            ? next
            : "/";

    private async Task<IResult> SignInAsync(SsoSettings settings, SsoClaims claims, string next, CancellationToken ct)
    {
        var assertion = assertions.Seal(settings.Issuer, claims.Subject, claims.Email, claims.Name, claims.Groups);
        await mediator.SendAsync(new SignInWithSso(assertion), ct);
        return Continue(next);
    }

    private static string RedirectUri(HttpRequest request) => $"{request.Scheme}://{request.Host}{CallbackPath}";

    private static bool IsSafeInPath(char c) => c is > ' ' and < '\u007f' and not '\\';

    private static IResult Failed(string code) => Results.Redirect("/sign-in?error=" + Uri.EscapeDataString(code));

    private static IResult Continue(string next)
    {
        var url = System.Net.WebUtility.HtmlEncode(next);
        return Results.Content(
            $"<!doctype html><meta charset=\"utf-8\"><meta http-equiv=\"refresh\" content=\"0;url={url}\"><title>Signing in</title><a href=\"{url}\">Continue</a>",
            "text/html; charset=utf-8");
    }
}
