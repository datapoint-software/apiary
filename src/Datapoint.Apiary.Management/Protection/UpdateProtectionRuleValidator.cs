using Datapoint.Apiary.Cluster.State;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class UpdateProtectionRuleValidator : AbstractValidator<UpdateProtectionRule>
{
    public UpdateProtectionRuleValidator(IClusterState cluster, TimeProvider time) => ProtectionRuleValidation.Rules(this, cluster, time);
}
