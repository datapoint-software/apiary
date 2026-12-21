using Datapoint.Apiary.Proxy.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using Yarp.ReverseProxy.Transforms;
using Yarp.ReverseProxy.Transforms.Builder;

namespace Datapoint.Apiary.Proxy.Protection;

public static class ResponseHardening
{
    private static readonly string[] s_revealing = ["Server", "X-Powered-By", "X-AspNet-Version", "X-AspNetMvc-Version", "X-Generator", "X-Runtime", "X-Version"];

    public static void Apply(TransformBuilderContext builder) => builder.AddResponseTransform(context =>
    {
        if (context.HttpContext.Features.Get<RoutePlan>() is not { Hardens: true } plan)
        {
            return default;
        }

        Harden(context.HttpContext, plan);
        return plan.Has(Checks.Errors) && context.HttpContext.Response.StatusCode >= 500 ? ReplaceErrorAsync(context) : default;
    });

    public static void Harden(HttpContext context, RoutePlan plan)
    {
        var headers = context.Response.Headers;
        if (plan.Has(Checks.Fingerprints))
        {
            foreach (var name in s_revealing)
            {
                headers.Remove(name);
            }
        }

        if (plan.Has(Checks.Headers))
        {
            AddMissing(headers, HeaderNames.XContentTypeOptions, "nosniff");
            AddMissing(headers, "Referrer-Policy", "strict-origin-when-cross-origin");
        }

        HardenBrowsing(context, plan, headers);
    }

    private static void HardenBrowsing(HttpContext context, RoutePlan plan, IHeaderDictionary headers)
    {
        if (plan.Has(Checks.Frames) && !headers.ContainsKey(HeaderNames.XFrameOptions) && !headers.ContentSecurityPolicy.ToString().Contains("frame-ancestors", StringComparison.OrdinalIgnoreCase))
        {
            headers.Append(HeaderNames.ContentSecurityPolicy, "frame-ancestors 'self'");
        }

        if (plan.Has(Checks.CrossOrigin))
        {
            AddMissing(headers, "Cross-Origin-Opener-Policy", "same-origin-allow-popups");
        }

        if (plan.Has(Checks.Cookies) && headers.SetCookie.Count > 0)
        {
            headers.SetCookie = Hardened(headers.SetCookie, context.Request.IsHttps);
        }

        if (plan.Extras.ContentSecurityPolicy is not { } policy)
        {
            return;
        }

        headers.Append(policy.ReportOnly ? HeaderNames.ContentSecurityPolicyReportOnly : HeaderNames.ContentSecurityPolicy, policy.Policy);
    }

    public static string HardenedCookie(string cookie, bool https)
    {
        var hardened = cookie;
        if (https && !HasAttribute(cookie, "secure"))
        {
            hardened += "; Secure";
        }

        if (!HasAttribute(cookie, "samesite"))
        {
            hardened += "; SameSite=Lax";
        }

        return hardened;
    }

    private static StringValues Hardened(StringValues cookies, bool https)
    {
        var values = new string?[cookies.Count];
        for (var i = 0; i < cookies.Count; i++)
        {
            values[i] = cookies[i] is { } cookie ? HardenedCookie(cookie, https) : null;
        }

        return new StringValues(values);
    }

    private static bool HasAttribute(string cookie, string name)
    {
        foreach (var part in cookie.AsSpan().Split(';'))
        {
            var attribute = cookie.AsSpan()[part].Trim();
            if (attribute.StartsWith(name, StringComparison.OrdinalIgnoreCase) && (attribute.Length == name.Length || attribute[name.Length] is '=' or ' '))
            {
                return true;
            }
        }

        return false;
    }

    private static void AddMissing(IHeaderDictionary headers, string name, string value)
    {
        if (headers.ContainsKey(name))
        {
            return;
        }

        headers[name] = value;
    }

    private static async ValueTask ReplaceErrorAsync(ResponseTransformContext context)
    {
        context.SuppressResponseBody = true;
        var response = context.HttpContext.Response;
        response.Headers.Remove(HeaderNames.ContentLength);
        response.Headers.Remove(HeaderNames.ContentEncoding);
        response.Headers.Remove(HeaderNames.TransferEncoding);
        var language = VisitorLanguage.From(context.HttpContext.Request);
        var html = PageLayout.Html(language, language.T("Something went wrong"), $"<h1>{language.T("Something went wrong")}</h1><p>{language.T("This site couldn't answer the request. Try again in a moment.")}</p>", brand: null, poweredBy: false);
        response.ContentType = "text/html; charset=utf-8";
        response.Headers.ContentLanguage = language.Code;
        await response.WriteAsync(html, context.HttpContext.RequestAborted);
    }
}
