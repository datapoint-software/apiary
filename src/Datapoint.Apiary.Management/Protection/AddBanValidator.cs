using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class AddBanValidator : AbstractValidator<AddBan>
{
    public AddBanValidator()
    {
        RuleFor(c => c.Network).Must(ProtectionLimits.IsBanNetwork).WithErrorCode(ErrorCodes.ProtectionBanNetwork);
        RuleFor(c => c.Note).Must(n => (n?.Trim().Length ?? 0) <= ProtectionLimits.MaximumNote).WithErrorCode(ErrorCodes.TooLong);
        RuleFor(c => c.Hours).InclusiveBetween(1, ProtectionLimits.MaximumBanHours).WithErrorCode(ErrorCodes.Range);
    }
}
