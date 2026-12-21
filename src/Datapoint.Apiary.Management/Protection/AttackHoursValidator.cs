using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class AttackHoursValidator : AbstractValidator<StartAttack>
{
    public AttackHoursValidator() => RuleFor(c => c.Hours).Must(ProtectionLimits.IsAttackHours).WithErrorCode(ErrorCodes.ProtectionAttackHours);
}
