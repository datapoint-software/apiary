using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Cluster.Protection;

[StateSchema(6)]
public sealed record ProtectionRuleSaved(ProtectionRule Rule) : IStateChange
{
    public ApiaryState Apply(ApiaryState state) => state with { ProtectionRules = state.ProtectionRules.SetItem(Rule.Id, Rule) };
}
