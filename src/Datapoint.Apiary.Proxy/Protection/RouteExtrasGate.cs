using System.Net;
using System.Net.Sockets;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Proxy.Forwarding;
using Datapoint.Apiary.Proxy.Pages;
using Datapoint.Apiary.Proxy.Protection.Countries;
using Datapoint.Apiary.Proxy.Protection.SignIn;
using Microsoft.AspNetCore.Http;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class RouteExtrasGate(PublicPages publicPages, CountryDatabase countries, ClientCertificateCheck certificates, ProtectionMetrics metrics, TimeProvider time)
{
    public const string SignInPath = "/.apiary/sign-in";
    public const string CountriesReason = "countries";
    public const string CertificateReason = "certificate";
    public const string JsonReason = "json";
    public const string ForwardedReason = "forwarded";
    private int _missingCountries;

    public IResult? Check(HttpContext context, Route route, RoutePlan plan, ProtectionSnapshot snapshot, IPAddress? address, out string? reason)
    {
        var extras = plan.Extras;
        reason = null;
        if (extras.Paths is { Count: > 0 } paths && !Allowed(paths, context.Request.Path.Value ?? "/"))
        {
            return publicPages.NotFound();
        }

        reason = Refusal(context, extras, snapshot, address);
        if (reason is not null)
        {
            return publicPages.Forbidden();
        }

        if (extras.ClientCertificates is { } settings && Certificate(context, route, plan, settings) is { } refused)
        {
            reason = CertificateReason;
            return refused;
        }

        return extras.SignIn is { } gate ? SignIn(context, route, gate) : null;
    }

    public static string SignInStart(Guid routeId, HttpRequest request, bool silent = false) =>
        $"{SignInPath}?route={routeId:N}&next={Uri.EscapeDataString(request.Path.Value + request.QueryString.Value)}{(silent ? "&silent=1" : "")}";

    private string? Refusal(HttpContext context, RouteExtras extras, ProtectionSnapshot snapshot, IPAddress? address)
    {
        if (extras.Datacenter && snapshot.Datacenters.Contains(address))
        {
            return ProtectionCatalog.Datacenter;
        }

        return extras.Countries is { } rule ? CountryRefusal(context, rule, address) : null;
    }

    private string? CountryRefusal(HttpContext context, CountryRule rule, IPAddress? address)
    {
        if (!countries.IsAvailable || countries.CountryOf(address) is not null || rule.Mode is CountryMode.Block || !IsPrivate(address))
        {
            return CountryAllowed(rule, address) ? null : CountriesReason;
        }

        return IsForwardedByStranger(context) ? ForwardedReason : null;
    }

    /// <summary>
    /// Whether a proxy that isn't trusted forwarded the request: its private address isn't the visitor's, so an allow
    /// list by country can't let it through as a local one.
    /// </summary>
    public static bool IsForwardedByStranger(HttpContext context)
    {
        if (context.Features.Get<ProxiedRequest>() is not null)
        {
            return false;
        }

        var headers = context.Request.Headers;
        return headers.ContainsKey(ForwardedChain.ForHeader) || headers.ContainsKey("Forwarded") || headers.ContainsKey("X-Real-IP");
    }

    private bool CountryAllowed(CountryRule rule, IPAddress? address)
    {
        if (!countries.IsAvailable)
        {
            if (Interlocked.Exchange(ref _missingCountries, 1) == 0)
            {
                metrics.Error();
            }

            return true;
        }

        var country = countries.CountryOf(address);
        if (country is null)
        {
            return rule.Mode is CountryMode.Block || IsPrivate(address);
        }

        return Listed(rule.Codes, country) == (rule.Mode is CountryMode.Allow);
    }

    private IResult? Certificate(HttpContext context, Route route, RoutePlan plan, ClientCertificates settings)
    {
        var headers = context.Request.Headers;
        if (settings.Header is { } header)
        {
            headers.Remove(header);
        }

        var certificate = context.Connection.ClientCertificate;
        if (!certificates.IsAccepted(route.Id, plan.Authority, certificate))
        {
            return publicPages.CertificateRequired(route);
        }

        if (settings.Header is not { } name)
        {
            return null;
        }

        headers[name] = IdentityHeaders.Encode(certificate!.Subject);
        return null;
    }

    private IResult? SignIn(HttpContext context, Route route, SignInGate gate)
    {
        var request = context.Request;
        var identity = RouteSignInCookie.Read(gate, route.Id, route.Host, request.Cookies[RouteSignInCookie.Name(route.Id)], time.GetUtcNow());
        if (identity is null)
        {
            return SignInNeeded(route, request);
        }

        if (!gate.SendIdentity)
        {
            return null;
        }

        IdentityHeaders.Set(request.Headers, identity);
        return null;
    }

    private IResult SignInNeeded(Route route, HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)) && ProtectionPages.WantsHtml(request)
            ? Results.Redirect(SignInStart(route.Id, request, request.Cookies.ContainsKey(RouteSignInCookie.Name(route.Id))))
            : publicPages.SignInRequired(route);

    private static bool Listed(IReadOnlyList<string> codes, string country)
    {
        foreach (var code in codes)
        {
            if (string.Equals(code, country, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsPrivate(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal || address.IsIPv6UniqueLocal;
        }

        Span<byte> bytes = stackalloc byte[4];
        return address.TryWriteBytes(bytes, out _) && IsPrivateIpv4(bytes);
    }

    private static bool IsPrivateIpv4(ReadOnlySpan<byte> b) =>
        b[0] is 10 or 127
        || (b[0] == 172 && b[1] is >= 16 and < 32)
        || (b[0] == 192 && b[1] == 168)
        || (b[0] == 169 && b[1] == 254)
        || (b[0] == 100 && b[1] is >= 64 and < 128);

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
