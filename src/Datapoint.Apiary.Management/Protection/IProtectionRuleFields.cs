using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Management.Protection;

public interface IProtectionRuleFields
{
    string Name { get; }

    RulePathMode PathMode { get; }

    string Path { get; }

    RuleAction Action { get; }

    bool Monitor { get; }

    Guid? ProjectId { get; }

    string? Method { get; }

    string? Header { get; }

    string? HeaderValue { get; }

    DateTimeOffset? Until { get; }
}
