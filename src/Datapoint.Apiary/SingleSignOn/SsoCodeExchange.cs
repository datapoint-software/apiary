using System.Net.Http.Headers;
using System.Text;
using Datapoint.Apiary.Cluster.SingleSignOn;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Security.Tokens;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Datapoint.Apiary.SingleSignOn;

public sealed partial class SsoCodeExchange(SsoProviders providers, ILogger<SsoCodeExchange> logger)
{
    private const string ClientSecretBasic = "client_secret_basic";
    private const string ClientSecretPost = "client_secret_post";
    private const int MaximumLogged = 200;

    public static string AuthorizationUrl(string endpoint, SsoSettings settings, string redirectUri, string state, string nonce, string verifier, bool silent = false)
    {
        var query = QueryString.Create(new KeyValuePair<string, string?>[]
        {
            new("response_type", "code"),
            new("client_id", settings.ClientId),
            new("redirect_uri", redirectUri),
            new("scope", "openid email profile"),
            new("state", state),
            new("nonce", nonce),
            new("code_challenge", SecretTokens.Hash(verifier)),
            new("code_challenge_method", "S256"),
        });
        if (silent)
        {
            query = query.Add("prompt", "none");
        }

        var separator = endpoint.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        return endpoint + separator + query.Value![1..];
    }

    public static string Printable(string value) =>
        new([.. value.Where(c => c is >= ' ' and <= '~').Take(MaximumLogged)]);

    public async Task<OpenIdConnectConfiguration?> DiscoverAsync(SsoSettings settings, CancellationToken ct)
    {
        try
        {
            var configuration = await providers.DiscoverAsync(settings.Issuer, ct);
            if (configuration.Issuer?.TrimEnd('/') == settings.Issuer)
            {
                return configuration;
            }

            LogIssuerMismatch(logger, settings.Issuer, Printable(configuration.Issuer ?? string.Empty));
            return null;
        }
        catch (InvalidOperationException exception)
        {
            LogDiscoveryFailed(logger, settings.Issuer, exception);
            return null;
        }
    }

    /// <summary>Whether a silent sign-in (prompt=none) failed only because the provider wants to ask the person something.</summary>
    public static bool NeedsInteraction(IQueryCollection query) =>
        query["error"].ToString() is "login_required" or "interaction_required" or "consent_required" or "account_selection_required";

    public bool IsProviderError(IQueryCollection query)
    {
        if (query["error"].ToString() is not { Length: > 0 } error)
        {
            return false;
        }

        LogProviderError(logger, Printable(error), Printable(query["error_description"].ToString()));
        return true;
    }

    public async Task<SsoClaims> ClaimsAsync(SsoSettings settings, string nonce, string verifier, IQueryCollection query, string redirectUri, CancellationToken ct)
    {
        var configuration = await DiscoverAsync(settings, ct);
        if (configuration?.TokenEndpoint is not { Length: > 0 } endpoint || Code(query, configuration) is not { } code)
        {
            throw ActionFailedException.Invalid(ErrorCodes.SsoFailed);
        }

        var idToken = await ExchangeAsync(endpoint, configuration, settings, verifier, code, redirectUri, ct)
            ?? throw ActionFailedException.Invalid(ErrorCodes.SsoFailed);
        var result = await ValidateAsync(idToken, configuration, settings, ct);
        if (!result.IsValid || result.SecurityToken is not JsonWebToken token || !SsoIdTokens.IsFor(token, settings, nonce))
        {
            LogTokenRefused(logger, result.Exception);
            throw ActionFailedException.Invalid(ErrorCodes.SsoFailed);
        }

        return SsoIdTokens.Read(token, settings.GroupsClaim) ?? throw ActionFailedException.Invalid(ErrorCodes.SsoNoEmail);
    }

    private async Task<TokenValidationResult> ValidateAsync(string idToken, OpenIdConnectConfiguration configuration, SsoSettings settings, CancellationToken ct)
    {
        var result = await SsoIdTokens.ValidateAsync(idToken, configuration, settings);
        if (!SsoIdTokens.IsKeyUnknown(result) || !providers.Refresh(settings.Issuer))
        {
            return result;
        }

        var refreshed = await DiscoverAsync(settings, ct);
        return refreshed is null ? result : await SsoIdTokens.ValidateAsync(idToken, refreshed, settings);
    }

    private async Task<string?> ExchangeAsync(
        string endpoint, OpenIdConnectConfiguration configuration, SsoSettings settings, string verifier, string code, string redirectUri, CancellationToken ct)
    {
        var methods = configuration.TokenEndpointAuthMethodsSupported;
        var post = methods.Contains(ClientSecretPost) && !methods.Contains(ClientSecretBasic);
        var (idToken, error) = await RedeemAsync(endpoint, settings, verifier, code, redirectUri, post, ct);
        if (!post && error == "invalid_client" && methods.Contains(ClientSecretPost))
        {
            (idToken, _) = await RedeemAsync(endpoint, settings, verifier, code, redirectUri, post: true, ct);
        }

        return idToken;
    }

    private async Task<(string? IdToken, string? Error)> RedeemAsync(
        string endpoint, SsoSettings settings, string verifier, string code, string redirectUri, bool post, CancellationToken ct)
    {
        List<KeyValuePair<string, string>> form =
        [
            new("grant_type", "authorization_code"),
            new("code", code),
            new("redirect_uri", redirectUri),
            new("code_verifier", verifier),
        ];
        if (post)
        {
            form.Add(new("client_id", settings.ClientId));
            form.Add(new("client_secret", settings.ClientSecret ?? string.Empty));
        }

        using var message = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new FormUrlEncodedContent(form) };
        if (!post)
        {
            message.Headers.Authorization = new AuthenticationHeaderValue("Basic", BasicCredentials(settings));
        }

        try
        {
            using var response = await providers.Client().SendAsync(message, ct);
            var body = await ReadAsync(response, ct);
            if (!response.IsSuccessStatusCode)
            {
                LogExchangeRefused(logger, (int)response.StatusCode, Printable(body?.Error ?? string.Empty));
                return (null, body?.Error);
            }

            return (body?.IdToken, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            LogExchangeFailed(logger, exception);
            return (null, null);
        }
    }

    private static string? Code(IQueryCollection query, OpenIdConnectConfiguration configuration) =>
        query["code"].ToString() is { Length: > 0 } code && query["iss"].ToString() is var iss && (iss.Length == 0 || iss == configuration.Issuer)
            ? code
            : null;

    private static async Task<SsoTokenResponse?> ReadAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync(SsoHostJsonContext.Default.SsoTokenResponse, ct);
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private static string BasicCredentials(SsoSettings settings) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(
            Uri.EscapeDataString(settings.ClientId) + ":" + Uri.EscapeDataString(settings.ClientSecret ?? string.Empty)));

    [LoggerMessage(Level = LogLevel.Warning, Message = "The identity provider refused the sign-in code with status {Status} and error {Error}.")]
    private static partial void LogExchangeRefused(ILogger logger, int status, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The identity provider answered the sign-in with error {Error}: {Description}")]
    private static partial void LogProviderError(ILogger logger, string error, string description);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The ID token from the identity provider was refused.")]
    private static partial void LogTokenRefused(ILogger logger, Exception? exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The identity provider at {Issuer} says its issuer is {Discovered}. They must be the same.")]
    private static partial void LogIssuerMismatch(ILogger logger, string issuer, string discovered);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Exchanging the sign-in code with the identity provider failed.")]
    private static partial void LogExchangeFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reading the identity provider's configuration from {Issuer} failed.")]
    private static partial void LogDiscoveryFailed(ILogger logger, string issuer, Exception exception);
}
