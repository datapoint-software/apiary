using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class ClusterAttackHoursValidator : AbstractValidator<StartClusterAttack>
{
    public ClusterAttackHoursValidator() => RuleFor(c => c.Hours).Must(ProtectionLimits.IsAttackHours).WithErrorCode(ErrorCodes.ProtectionAttackHours);
}
