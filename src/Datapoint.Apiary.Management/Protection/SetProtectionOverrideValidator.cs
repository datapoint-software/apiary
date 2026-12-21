using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class SetProtectionOverrideValidator : AbstractValidator<SetProtectionOverride>
{
    public SetProtectionOverrideValidator()
    {
        RuleFor(c => c.Protection).Must(ProtectionCatalog.IsKnown).WithErrorCode(ErrorCodes.ProtectionUnknown);
        RuleFor(c => c.Note).Must(n => (n?.Trim().Length ?? 0) <= ProtectionLimits.MaximumNote).WithErrorCode(ErrorCodes.TooLong);
    }
}
