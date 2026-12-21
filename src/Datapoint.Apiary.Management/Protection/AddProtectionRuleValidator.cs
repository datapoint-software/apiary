using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class AddProtectionRuleValidator : AbstractValidator<AddProtectionRule>
{
    public AddProtectionRuleValidator(IClusterState cluster, TimeProvider time)
    {
        RuleFor(r => r.Name).Must(_ => cluster.Current.ProtectionRules.Count < ProtectionRule.MaximumRules).WithErrorCode(ErrorCodes.ProtectionRulesTooMany);
        ProtectionRuleValidation.Rules(this, cluster, time);
    }
}
