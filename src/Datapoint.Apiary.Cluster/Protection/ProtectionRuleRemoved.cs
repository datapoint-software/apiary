using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record ProtectionRuleRemoved(Guid RuleId) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { ProtectionRules = state.ProtectionRules.Remove(RuleId) };
}
