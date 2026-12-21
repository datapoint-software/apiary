using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Datapoint.Apiary.Cluster.Brands;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Proxy.Pages;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ProtectionPages(IClusterState cluster, IOptions<VisitorPageOptions> options)
{
    public const string Script =
        "(async()=>{const f=document.getElementById('challenge');if(!f||!window.crypto||!crypto.subtle)return;const t=f.elements.token.value,e=new TextEncoder();" +
        "for(let n=0;;n++){const h=new Uint8Array(await crypto.subtle.digest('SHA-256',e.encode(t+':'+n)));if(h[0]===0&&h[1]===0){f.elements.answer.value=n;f.submit();return}}})();";

    public static readonly string ChallengePolicy =
        $"default-src 'none'; img-src data:; style-src 'unsafe-inline'; script-src 'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(Script)))}'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";

    private static readonly IResult s_empty = Results.StatusCode(StatusCodes.Status403Forbidden);
    private readonly ConcurrentDictionary<string, byte[]> _banned = new(StringComparer.Ordinal);

    public static bool WantsHtml(HttpRequest request) =>
        request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);

    public IResult Blocked(HttpContext context, Route route, string reference)
    {
        if (!WantsHtml(context.Request))
        {
            context.Response.Headers["X-Apiary-Reference"] = reference;
            return s_empty;
        }

        return new VisitorPage(language => PageLayout.Render(
            StatusCodes.Status403Forbidden,
            language,
            language.T("Blocked"),
            $"<h1>{language.T("This request was blocked")}</h1><p>{language.T("It looked like an attack on this site. If you think it shouldn't have been blocked, contact whoever runs it and quote this reference:")}</p><p class=\"data\" style=\"margin-top:var(--space-3)\">{reference}</p>",
            BrandOf(route),
            options.Value.ShowPoweredBy));
    }

    public IResult Banned(HttpContext context)
    {
        if (!WantsHtml(context.Request))
        {
            return s_empty;
        }

        var language = VisitorLanguage.From(context.Request);
        var body = _banned.GetOrAdd(language.Code, _ => Encoding.UTF8.GetBytes(PageLayout.Html(
            language,
            language.T("Blocked"),
            $"<h1>{language.T("Your network is blocked for a while")}</h1><p>{language.T("Too many suspicious requests came from it. Try again later. If you think this is a mistake, contact whoever runs this site.")}</p>",
            brand: null,
            poweredBy: false)));
        return new BytesPage(body, language.Code);
    }

    public IResult Challenge(HttpContext context, Route route, string token, bool tooSoon)
    {
        var request = context.Request;
        var returnTo = WebUtility.HtmlEncode($"{request.PathBase}{request.Path}{request.QueryString}");
        var action = WebUtility.HtmlEncode($"{request.PathBase}{request.Path}?{ChallengeTokens.Marker}");
        return new VisitorPage(language => PageLayout.Secured(Results.Content(
            PageLayout.Html(
                language,
                language.T("Checking your browser"),
                $"""
                <h1>{language.T("Checking your browser")}</h1><p>{language.T("This site is getting a lot of automated traffic, so your browser shows it isn't a bot first. It takes a few seconds and happens once a day.")}</p>
                <form id="challenge" method="post" action="{action}"><input type="hidden" name="token" value="{token}"><input type="hidden" name="answer" value=""><input type="hidden" name="return" value="{returnTo}">
                {(tooSoon ? $"<p class=\"error\" role=\"alert\">{language.T("Wait a few seconds, then continue.")}</p>" : "")}<button type="submit">{language.T("Continue")}</button></form>
                <script>{Script}</script>
                """,
                BrandOf(route),
                options.Value.ShowPoweredBy),
            "text/html; charset=utf-8",
            statusCode: StatusCodes.Status403Forbidden), ChallengePolicy));
    }

    private VisitorBrand? BrandOf(Route route)
    {
        var state = cluster.Current;
        return state.Projects.TryGetValue(route.ProjectId, out var project) && project.Brand is { } brand ? brand : state.Brand;
    }

    private sealed class BytesPage(byte[] body, string language) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            var response = httpContext.Response;
            response.StatusCode = StatusCodes.Status403Forbidden;
            response.ContentType = "text/html; charset=utf-8";
            response.ContentLength = body.Length;
            response.Headers.ContentLanguage = language;
            response.Headers.Append(HeaderNames.Vary, HeaderNames.AcceptLanguage);
            response.Headers.ContentSecurityPolicy = PageLayout.Policy;
            response.Headers.XContentTypeOptions = "nosniff";
            response.Headers.CacheControl = "no-store";
            return response.Body.WriteAsync(body).AsTask();
        }
    }
}
