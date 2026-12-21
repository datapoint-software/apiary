using Datapoint.Apiary.Proxy.Protection;

namespace Datapoint.Apiary.Tests.Proxy.Protection;

public sealed class RequestCheckTests
{
    [Theory]
    [InlineData("/files/%2fetc/passwd")]
    [InlineData("/files/%5c..%5cwin.ini")]
    [InlineData("/a/../b")]
    [InlineData("/a/%2e%2e/b")]
    [InlineData("/a\\b")]
    [InlineData("/name%00.jpg")]
    [InlineData("/caf%C3")]
    public void Paths_that_could_slip_past_routing_are_unsafe(string target) =>
        Assert.True(RequestTargets.IsUnsafePath(target));

    [Theory]
    [InlineData("/")]
    [InlineData("/caf%C3%A9?q=%2F")]
    [InlineData("/docs/v1.2/index.html?next=../a")]
    [InlineData("/search?q=a%2fb")]
    public void Ordinary_paths_are_safe(string target) =>
        Assert.False(RequestTargets.IsUnsafePath(target));

    [Theory]
    [InlineData("/.env", true)]
    [InlineData("/app/.git/config", true)]
    [InlineData("/backup.sql", true)]
    [InlineData("/.well-known/acme-challenge/x", false)]
    [InlineData("/environment", false)]
    [InlineData("/static/app.js", false)]
    public void Sensitive_files_are_recognized(string path, bool sensitive) =>
        Assert.Equal(sensitive, Signatures.IsSensitiveFile(path));

    [Theory]
    [InlineData("sqlmap/1.7.2#stable (https://sqlmap.org)", true)]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/131.0 Safari/537.36", false)]
    public void Attack_tools_are_recognized(string agent, bool tool) =>
        Assert.Equal(tool, Signatures.IsAttackTool(agent));

    [Theory]
    [InlineData("curl/8.5.0", true)]
    [InlineData("", true)]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) Safari/605.1.15", false)]
    public void Scripted_clients_are_recognized(string agent, bool scripted) =>
        Assert.Equal(scripted, Signatures.IsScripted(agent));

    [Fact]
    public void A_search_bot_is_genuine_only_from_its_own_hosts()
    {
        var google = Signatures.ClaimedSearchBot("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)");

        Assert.Equal((true, false), (Signatures.IsSearchBotHost(google, "crawl-66-249-66-1.googlebot.com"), Signatures.IsSearchBotHost(google, "googlebot.com.evil.example")));
    }

    [Theory]
    [InlineData("${jndi:ldap://x}")]
    [InlineData("/cgi-bin/../../etc/passwd")]
    [InlineData("() { :; }; /bin/bash -c id")]
    public void Known_exploits_are_recognized(string text) =>
        Assert.True(Signatures.HasExploit(text));

    [Fact]
    public void Ordinary_text_has_no_exploit() =>
        Assert.False(Signatures.HasExploit("/products?page=2&sort=price"));

    [Fact]
    public void Encoded_text_is_decoded_twice()
    {
        Span<char> buffer = stackalloc char[64];

        var length = PercentDecoding.Decode("q=%2524%257Bjndi%253A+x", buffer);

        Assert.Equal("q=${jndi: x", buffer[..length].ToString());
    }
}
