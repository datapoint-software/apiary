using System.Text.RegularExpressions;
using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class RulePlan
{
    private static readonly TimeSpan s_regexTimeout = TimeSpan.FromMilliseconds(50);
    private readonly ProtectionRule _rule;
    private readonly Regex? _regex;

    private RulePlan(ProtectionRule rule, Regex? regex)
    {
        _rule = rule;
        _regex = regex;
    }

    public Guid Id => _rule.Id;

    public RuleAction Action => _rule.Action;

    public bool Monitor => _rule.Monitor;

    public string Reason { get; } = "rule";

    public static RulePlan? Compile(ProtectionRule rule)
    {
        if (rule.PathMode is not RulePathMode.Regex)
        {
            return new RulePlan(rule, null);
        }

        try
        {
            return new RulePlan(rule, new Regex(rule.Path, RegexOptions.NonBacktracking | RegexOptions.CultureInvariant, s_regexTimeout));
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    public bool Matches(string method, ReadOnlySpan<char> path, Func<string, string?> header)
    {
        if (_rule.Method is { } wanted && !string.Equals(wanted, method, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var pathMatches = _regex is { } regex ? regex.IsMatch(path) : path.StartsWith(_rule.Path, StringComparison.OrdinalIgnoreCase);
        if (!pathMatches)
        {
            return false;
        }

        return _rule.Header is not { } name || (header(name) is { } value && value.Contains(_rule.HeaderValue ?? "", StringComparison.OrdinalIgnoreCase));
    }
}
