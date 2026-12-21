using System.Buffers;

namespace Datapoint.Apiary.Proxy.Protection;

public static class Signatures
{
    private static readonly SearchValues<string> s_sensitive = Ignoring(
        "/.env", "/.git/", "/.git", "/.svn/", "/.hg/", "/.ds_store", "/.aws/", "/.ssh/", "/.htpasswd", "/.htaccess", "/.npmrc",
        "/.dockercfg", "/.docker/config.json", "/.kube/config", "/.vscode/", "/.idea/", "/id_rsa", "/id_ed25519", "/wp-config.php",
        "/config.php.bak", "/web.config.bak", "/phpinfo.php", "/server-status", "/.bash_history", "/docker-compose.yml", "/.terraform/");

    private static readonly string[] s_sensitiveEndings = [".sql", ".sql.gz", ".bak", ".swp", ".old", ".env", "~"];

    private static readonly SearchValues<string> s_honeypots = Ignoring(
        "/wp-login.php", "/wp-admin/", "/xmlrpc.php", "/phpmyadmin", "/pma/", "/cgi-bin/", "/boaform/", "/hnap1", "/actuator/",
        "/vendor/phpunit/", "/solr/admin/", "/manager/html", "/owa/auth/", "/remote/login", "/console/login", "/telescope/requests");

    private static readonly SearchValues<string> s_logins = Ignoring(
        "/login", "/signin", "/sign-in", "/sign_in", "/logon", "/wp-login.php", "/auth", "/session", "/oauth/token", "/token",
        "/j_security_check", "/xmlrpc.php");

    private static readonly SearchValues<string> s_tools = Ignoring(
        "sqlmap", "nikto", "nmap", "masscan", "zgrab", "nuclei", "acunetix", "nessus", "openvas", "wpscan", "dirbuster", "gobuster",
        "ffuf", "feroxbuster", "wfuzz", "hydra", "havij", "netsparker", "jaeles", "whatweb", "zmeu", "morfeus", "commix", "arachni",
        "w3af", "fimap", "skipfish", "xsstrike", "dirsearch", "interactsh");

    private static readonly SearchValues<string> s_scripted = Ignoring(
        "curl/", "wget/", "python-requests", "python-urllib", "python-httpx", "aiohttp", "go-http-client", "java/", "okhttp",
        "libwww-perl", "axios/", "node-fetch", "undici", "scrapy", "apache-httpclient", "guzzlehttp", "httpclient", "ruby", "php/",
        "powershell", "winhttp", "headlesschrome", "phantomjs");

    private static readonly SearchValues<string> s_aiCrawlers = Ignoring(
        "gptbot", "chatgpt-user", "oai-searchbot", "claudebot", "claude-web", "claude-user", "claude-searchbot", "anthropic-ai",
        "ccbot", "perplexitybot", "perplexity-user", "bytespider", "amazonbot", "meta-externalagent", "meta-externalfetcher",
        "facebookbot", "diffbot", "cohere-ai", "youbot", "omgilibot", "imagesiftbot", "timpibot", "applebot-extended", "petalbot");

    private static readonly (string Agent, string[] Hosts)[] s_searchBots =
    [
        ("googlebot", [".googlebot.com", ".google.com", ".googleusercontent.com"]),
        ("google-inspectiontool", [".googlebot.com", ".google.com"]),
        ("bingbot", [".search.msn.com"]),
        ("applebot", [".applebot.apple.com"]),
        ("yandexbot", [".yandex.ru", ".yandex.net", ".yandex.com"]),
        ("baiduspider", [".baidu.com", ".baidu.jp"]),
        ("slurp", [".crawl.yahoo.net"]),
    ];

    private static readonly SearchValues<string> s_exploits = Ignoring(
        "${jndi:", "${${", "/etc/passwd", "/etc/shadow", "../../", "..\\..\\", "php://", "phar://", "expect://", "%{(#", "${(#",
        "class.module.classloader", "() {", "allow_url_include", "auto_prepend_file", "/proc/self/environ", "<?php", "/bin/sh -c",
        "cmd.exe /c", "${@", "#{t(", "{{7*7}}", "xdebug_session_start");

    private static readonly SearchValues<string> s_injections = Ignoring(
        "union select", "union all select", "' or '1'='1", "\" or \"1\"=\"1", " or 1=1", "<script", "javascript:", "onerror=",
        "onload=", "sleep(", "benchmark(", "waitfor delay", "information_schema", "xp_cmdshell", "<iframe", "document.cookie",
        "pg_sleep", "load_file(", "into outfile", "<svg/onload");

    public static int SearchBotCount => s_searchBots.Length;

    public static bool IsSensitiveFile(ReadOnlySpan<char> path)
    {
        if (path.StartsWith("/.well-known/", StringComparison.Ordinal))
        {
            return false;
        }

        if (path.ContainsAny(s_sensitive))
        {
            return true;
        }

        foreach (var ending in s_sensitiveEndings)
        {
            if (path.EndsWith(ending, StringComparison.OrdinalIgnoreCase) && path.Length > ending.Length + 1)
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsHoneypot(ReadOnlySpan<char> path) => path.ContainsAny(s_honeypots);

    public static bool IsLogin(ReadOnlySpan<char> path) => path.ContainsAny(s_logins);

    public static bool IsAttackTool(ReadOnlySpan<char> agent) => agent.ContainsAny(s_tools);

    public static bool IsScripted(ReadOnlySpan<char> agent) => agent.IsWhiteSpace() || agent.ContainsAny(s_scripted);

    public static bool IsAiCrawler(ReadOnlySpan<char> agent) => agent.ContainsAny(s_aiCrawlers);

    public static int ClaimedSearchBot(ReadOnlySpan<char> agent)
    {
        for (var i = 0; i < s_searchBots.Length; i++)
        {
            if (agent.Contains(s_searchBots[i].Agent, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    public static bool IsSearchBotHost(int bot, string host)
    {
        foreach (var suffix in s_searchBots[bot].Hosts)
        {
            if (host.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) || host.EndsWith(suffix + ".", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static bool HasExploit(ReadOnlySpan<char> text) => text.ContainsAny(s_exploits);

    public static bool HasInjection(ReadOnlySpan<char> text) => text.ContainsAny(s_injections);

    private static SearchValues<string> Ignoring(params string[] values) => SearchValues.Create(values, StringComparison.OrdinalIgnoreCase);
}
