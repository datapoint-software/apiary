using System.Globalization;
using System.Net;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Proxy.Pages;
using Datapoint.Apiary.Proxy.Protection.Countries;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed partial class ProtectionGate(
    ProtectionPlans plans,
    ProtectionEvents events,
    ProtectionMetrics metrics,
    ProtectionCounters counters,
    PendingBans pending,
    Banning banning,
    SearchBotVerifier bots,
    ChallengeTokens challenges,
    ProtectionPages pages,
    PublicPages publicPages,
    RouteExtrasGate extras,
    CountryDatabase countries,
    ILogger<ProtectionGate> logger)
{
    private const int ScannerLimit = 30;
    private const int LoginLimit = 20;
    private static readonly TimeSpan s_scannerPeriod = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan s_loginPeriod = TimeSpan.FromMinutes(5);

    public ProtectionVerdict Inspect(HttpContext context, Route route)
    {
        try
        {
            return InspectCore(context, route);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            metrics.Error();
            LogCheckFailed(exception, route.Id);
            return ProtectionVerdict.Pass;
        }
    }

    public async Task AfterAsync(HttpContext context, Route route, ProtectionVerdict verdict, Func<HttpContext, Route, Task> rest)
    {
        try
        {
            if (verdict.Plan?.Extras.Json is { } json && await JsonRefusalAsync(context, route, json) is { } status)
            {
                context.Response.StatusCode = status;
                return;
            }

            await rest(context, route);
        }
        finally
        {
            if (verdict.Slot >= 0)
            {
                counters.Requests.Exit(verdict.Slot);
            }

            if (verdict.Plan is { Watches: true } plan)
            {
                Watch(context, route, plan);
            }
        }
    }

    private async Task<int?> JsonRefusalAsync(HttpContext context, Route route, JsonLimits limits)
    {
        var status = await JsonBodies.CheckAsync(context.Request, limits, context.RequestAborted);
        if (status == StatusCodes.Status200OK)
        {
            return null;
        }

        Record(context, route, ProtectionOutcome.Blocked, RouteExtrasGate.JsonReason);
        return status;
    }

    private ProtectionVerdict InspectCore(HttpContext context, Route route)
    {
        var snapshot = plans.Current();
        var address = context.Connection.RemoteIpAddress;
        if (Denied(context, route, snapshot, address) is { } denied)
        {
            return Stop(denied);
        }

        if (!snapshot.Routes.TryGetValue(route.Id, out var plan))
        {
            return ProtectionVerdict.Pass;
        }

        context.Features.Set(plan);
        var path = context.Request.Path.Value ?? "/";
        var skips = Skips(plan, path, address, out var skippedRules);
        if (extras.Check(context, route, plan, snapshot, address, out var reason) is { } refused)
        {
            if (reason is not null)
            {
                Record(context, route, ProtectionOutcome.Blocked, reason);
            }

            return Stop(refused);
        }

        if (plan.Level is AppliedLevel.Off)
        {
            return plan.Extras.Json is null ? ProtectionVerdict.Pass : new ProtectionVerdict(null, plan, -1);
        }

        if (Checked(context, route, plan, snapshot, path, address, skips, skippedRules) is { } blocked)
        {
            return Stop(blocked);
        }

        return Concurrency(context, route, plan, address, skips);
    }

    private IResult? Denied(HttpContext context, Route route, ProtectionSnapshot snapshot, IPAddress? address)
    {
        if (snapshot.Deny.Contains(address) || snapshot.Blocked.Contains(address))
        {
            Record(context, route, ProtectionOutcome.Blocked, snapshot.Deny.Contains(address) ? "deny" : "list");
            return pages.Banned(context);
        }

        if (!snapshot.Bans.Contains(address) && !pending.Pending.Contains(address))
        {
            return null;
        }

        metrics.Request(ProtectionOutcome.Blocked, "ban", route.Id);
        return pages.Banned(context);
    }

    private IResult? Checked(HttpContext context, Route route, RoutePlan plan, ProtectionSnapshot snapshot, string path, IPAddress? address, Checks skips, IReadOnlyList<Guid>? skippedRules)
    {
        foreach (var check in s_order)
        {
            if (!plan.Has(check) || !Matches(check, context, path, address))
            {
                continue;
            }

            if (Decide(context, route, plan, check, skips) is { } result)
            {
                return result;
            }
        }

        if (plan.Has(Checks.Rules) && Rule(context, route, plan, path, skips, skippedRules) is { } ruled)
        {
            return ruled;
        }

        if (plan.Has(Checks.Injection) && HasInjection(context.Request, path) && Decide(context, route, plan, Checks.Injection, skips) is { } injected)
        {
            return injected;
        }

        return Limits(context, route, plan, snapshot, address, skips);
    }

    private IResult? Limits(HttpContext context, Route route, RoutePlan plan, ProtectionSnapshot snapshot, IPAddress? address, Checks skips)
    {
        if (plan.Has(Checks.Rate) && !counters.Limits.TryAcquire(plan.Scope, address, plan.RequestsPerMinute, out var retryAfter))
        {
            return Limited(context, route, plan, Checks.Rate, skips, retryAfter);
        }

        if (plan.Has(Checks.Fingerprint) && context.Features.Get<TlsFingerprintFeature>() is { } fingerprint
            && !counters.Limits.TryAcquireKey(plan.Scope, fingerprint.Ja4, plan.RequestsPerMinute * 10, TimeSpan.FromMinutes(1), out var fingerprintRetry))
        {
            return Limited(context, route, plan, Checks.Fingerprint, skips, fingerprintRetry);
        }

        if (plan.Has(Checks.Datacenter) && snapshot.Datacenters.Contains(address) && Decide(context, route, plan, Checks.Datacenter, skips) is { } datacenter)
        {
            return datacenter;
        }

        return plan.Has(Checks.Challenge) ? Challenge(context, route, plan, skips) : null;
    }

    private static readonly Checks[] s_order = [Checks.Methods, Checks.StandardMethods, Checks.Http10, Checks.Files, Checks.Tools, Checks.Scripted, Checks.AiCrawlers, Checks.FakeBots, Checks.Signatures];

    private bool Matches(Checks check, HttpContext context, string path, IPAddress? address)
    {
        var request = context.Request;
        return check switch
        {
            Checks.Methods => request.Method is "TRACE" or "TRACK" or "CONNECT" or "DEBUG",
            Checks.StandardMethods => request.Method is not ("GET" or "HEAD" or "POST" or "PUT" or "PATCH" or "DELETE" or "OPTIONS"),
            Checks.Http10 => request.Protocol is "HTTP/1.0" or "HTTP/0.9",
            Checks.Files => Signatures.IsSensitiveFile(path),
            Checks.Tools => Signatures.IsAttackTool(request.Headers.UserAgent.ToString()),
            Checks.Scripted => Signatures.IsScripted(request.Headers.UserAgent.ToString()),
            Checks.AiCrawlers => Signatures.IsAiCrawler(request.Headers.UserAgent.ToString()),
            Checks.FakeBots => IsFakeBot(request, address),
            Checks.Signatures => HasExploit(request, path),
            _ => false,
        };
    }

    private bool IsFakeBot(HttpRequest request, IPAddress? address)
    {
        var bot = Signatures.ClaimedSearchBot(request.Headers.UserAgent.ToString());
        return bot >= 0 && address is not null && bots.IsGenuine(address, bot) is false;
    }

    private static bool HasExploit(HttpRequest request, string path)
    {
        if (Signatures.HasExploit(path) || Decoded(request.QueryString.Value, Signatures.HasExploit))
        {
            return true;
        }

        foreach (var header in request.Headers)
        {
            foreach (var value in header.Value)
            {
                if (value is not null && Signatures.HasExploit(value))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasInjection(HttpRequest request, string path) =>
        Signatures.HasInjection(path) || Decoded(request.QueryString.Value, Signatures.HasInjection);

    private static bool Decoded(string? text, SpanPredicate check)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (text.Length > 4096)
        {
            return check(text);
        }

        Span<char> buffer = stackalloc char[text.Length];
        return check(buffer[..PercentDecoding.Decode(text, buffer)]);
    }

    private IResult? Decide(HttpContext context, Route route, RoutePlan plan, Checks check, Checks skips)
    {
        var reason = CheckIds.IdOf(check);
        if ((skips & check) == check)
        {
            Record(context, route, ProtectionOutcome.Allowed, reason);
            return null;
        }

        if (plan.Monitor)
        {
            Record(context, route, ProtectionOutcome.WouldBlock, reason);
            return null;
        }

        var reference = Record(context, route, ProtectionOutcome.Blocked, reason);
        return check is Checks.Files ? publicPages.NotFound() : pages.Blocked(context, route, reference);
    }

    private IResult? Limited(HttpContext context, Route route, RoutePlan plan, Checks check, Checks skips, TimeSpan retryAfter)
    {
        if (Decide(context, route, plan, check, skips) is null)
        {
            return null;
        }

        context.Response.Headers.RetryAfter = ((long)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        return publicPages.TooManyRequests();
    }

    private IResult? Rule(HttpContext context, Route route, RoutePlan plan, string path, Checks skips, IReadOnlyList<Guid>? skippedRules)
    {
        var request = context.Request;
        foreach (var rule in plan.Rules)
        {
            if (!rule.Matches(request.Method, path, name => request.Headers[name].ToString()))
            {
                continue;
            }

            var reason = $"rule:{rule.Id}";
            if ((skips & Checks.Rules) == Checks.Rules || skippedRules?.Contains(rule.Id) == true)
            {
                Record(context, route, ProtectionOutcome.Allowed, reason);
                continue;
            }

            if (rule.Monitor || plan.Monitor)
            {
                Record(context, route, ProtectionOutcome.WouldBlock, reason);
                continue;
            }

            return RuleAction(context, route, plan, rule, reason);
        }

        return null;
    }

    private IResult? RuleAction(HttpContext context, Route route, RoutePlan plan, RulePlan rule, string reason)
    {
        var address = context.Connection.RemoteIpAddress;
        switch (rule.Action)
        {
            case Cluster.Protection.RuleAction.Ban when address is not null:
                Record(context, route, ProtectionOutcome.Banned, reason);
                Ban(BanNetworks.Of(address), reason, route.Id);
                return pages.Banned(context);
            case Cluster.Protection.RuleAction.Challenge:
                return Challenge(context, route, plan, Checks.None);
            default:
                return pages.Blocked(context, route, Record(context, route, ProtectionOutcome.Blocked, reason));
        }
    }

    private IResult? Challenge(HttpContext context, Route route, RoutePlan plan, Checks skips)
    {
        var request = context.Request;
        var address = context.Connection.RemoteIpAddress;
        if ((skips & Checks.Challenge) == Checks.Challenge || challenges.HasPass(request.Cookies[ChallengeTokens.CookieName(request.IsHttps)], route.Host, address))
        {
            return null;
        }

        if (HttpMethods.IsPost(request.Method) && request.QueryString.Value?.Contains(ChallengeTokens.Marker, StringComparison.Ordinal) == true)
        {
            return new ChallengeResponse(challenges, pages, route, (ctx, outcome) => Record(ctx, route, outcome, ProtectionCatalog.Challenge));
        }

        if (!HttpMethods.IsGet(request.Method) || !ProtectionPages.WantsHtml(request))
        {
            return null;
        }

        if (plan.Monitor)
        {
            Record(context, route, ProtectionOutcome.WouldBlock, ProtectionCatalog.Challenge);
            return null;
        }

        Record(context, route, ProtectionOutcome.Challenged, ProtectionCatalog.Challenge);
        return pages.Challenge(context, route, challenges.Issue(route.Host, address), tooSoon: false);
    }

    private ProtectionVerdict Concurrency(HttpContext context, Route route, RoutePlan plan, IPAddress? address, Checks skips)
    {
        if (!plan.Has(Checks.Concurrency) || address is null || plan.Monitor)
        {
            return new ProtectionVerdict(null, plan, -1);
        }

        var slot = counters.Requests.Slot(address);
        if (counters.Requests.TryEnter(slot, plan.ConcurrentRequests))
        {
            return new ProtectionVerdict(null, plan, slot);
        }

        return Decide(context, route, plan, Checks.Concurrency, skips) is null
            ? new ProtectionVerdict(null, plan, -1)
            : Stop(publicPages.TooManyRequests());
    }

    private void Watch(HttpContext context, Route route, RoutePlan plan)
    {
        var address = context.Connection.RemoteIpAddress;
        var status = context.Response.StatusCode;
        if (address is null || status < 400)
        {
            return;
        }

        var path = context.Request.Path.Value ?? "/";
        if (plan.Has(Checks.Scanners) && status == StatusCodes.Status404NotFound)
        {
            WatchScanner(context, route, plan, address, path);
            return;
        }

        if (!plan.Has(Checks.Logins) || status is not (StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden) || !Signatures.IsLogin(path))
        {
            return;
        }

        WatchLogin(context, route, plan, address);
    }

    private void WatchScanner(HttpContext context, Route route, RoutePlan plan, IPAddress address, string path)
    {
        if (!Signatures.IsHoneypot(path) && counters.Limits.TryAcquire("protection:404", address, ScannerLimit, s_scannerPeriod, out _))
        {
            return;
        }

        Banned(context, route, plan, BanNetworks.Of(address), ProtectionCatalog.Scanners);
    }

    private void WatchLogin(HttpContext context, Route route, RoutePlan plan, IPAddress address)
    {
        if (!counters.Limits.TryAcquire("protection:login", address, LoginLimit, s_loginPeriod, out _))
        {
            Banned(context, route, plan, BanNetworks.Of(address), ProtectionCatalog.Logins);
            return;
        }

        var wide = BanNetworks.Wide(address);
        if (counters.Limits.TryAcquireKey("protection:login-network", wide, LoginLimit, s_loginPeriod, out _))
        {
            return;
        }

        Banned(context, route, plan, wide, ProtectionCatalog.Logins);
    }

    private void Banned(HttpContext context, Route route, RoutePlan plan, string network, string reason)
    {
        if (plan.Monitor)
        {
            Record(context, route, ProtectionOutcome.WouldBlock, reason);
            return;
        }

        Record(context, route, ProtectionOutcome.Banned, reason);
        Ban(network, reason, route.Id);
    }

    private void Ban(string network, string reason, Guid routeId)
    {
        banning.Add(network, reason, routeId);
        metrics.Ban(reason);
    }

    private static Checks Skips(RoutePlan plan, string path, IPAddress? address, out IReadOnlyList<Guid>? rules)
    {
        rules = null;
        if (plan.Exemptions.Count == 0)
        {
            return Checks.None;
        }

        var skips = Checks.None;
        List<Guid>? skipped = null;
        foreach (var exemption in plan.Exemptions)
        {
            var applies = exemption.Path is { } prefix ? path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) : exemption.Addresses?.Contains(address) == true;
            if (!applies)
            {
                continue;
            }

            skips |= exemption.All ? Checks.All : exemption.Skips;
            if (exemption.Rule is { } rule)
            {
                (skipped ??= []).Add(rule);
            }
        }

        rules = skipped;
        return skips;
    }

    private string Record(HttpContext context, Route route, ProtectionOutcome outcome, string reason)
    {
        metrics.Request(outcome, reason, route.Id);
        var request = context.Request;
        var address = context.Connection.RemoteIpAddress;
        return events.Record(outcome, reason, route.Id, address, request.Method, $"{request.Path}{request.QueryString}", request.Headers.UserAgent.ToString(), countries.CountryOf(address));
    }

    private static ProtectionVerdict Stop(IResult result) => new(result, null, -1);

    [LoggerMessage(Level = LogLevel.Warning, Message = "A protection check failed on route {RouteId}, so the request went through")]
    private partial void LogCheckFailed(Exception exception, Guid routeId);

    private delegate bool SpanPredicate(ReadOnlySpan<char> text);
}
