using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class AddBanValidator : AbstractValidator<AddBan>
{
    public AddBanValidator()
    {
        RuleFor(c => c.Network).Must(ProtectionLimits.IsBanNetwork).WithErrorCode(ErrorCodes.ProtectionBanNetwork);
        RuleFor(c => c.Note).Cascade(CascadeMode.Stop)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithErrorCode(ErrorCodes.Required)
            .Must(n => n.Trim().Length <= ProtectionLimits.MaximumNote).WithErrorCode(ErrorCodes.TooLong);
        RuleFor(c => c.Hours).InclusiveBetween(1, ProtectionLimits.MaximumBanHours).WithErrorCode(ErrorCodes.Range);
    }
}
