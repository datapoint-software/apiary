using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Validation;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class AddDenyEntryValidator : AbstractValidator<AddDenyEntry>
{
    public AddDenyEntryValidator(IClusterState cluster, TimeProvider time)
    {
        RuleFor(c => c.Range).Cascade(CascadeMode.Stop)
            .Must(r => !string.IsNullOrWhiteSpace(r)).WithErrorCode(ErrorCodes.Required)
            .Must(r => RuleExtensions.IsIpRange(r.Trim())).WithErrorCode(ErrorCodes.IpRangeInvalid)
            .Must(r => !ProtectionLimits.IsEverything(r)).WithErrorCode(ErrorCodes.ProtectionDenyEverything)
            .Must(r => !cluster.Current.DenyList.Values.Any(e => e.Range == DenyListHandler.Canonical(r))).WithErrorCode(ErrorCodes.ProtectionDenyDuplicate)
            .Must(_ => cluster.Current.DenyList.Count < ProtectionLimits.MaximumDenyEntries).WithErrorCode(ErrorCodes.IpRangeTooMany);
        RuleFor(c => c.Note).Cascade(CascadeMode.Stop)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithErrorCode(ErrorCodes.Required)
            .Must(n => n.Trim().Length <= ProtectionLimits.MaximumNote).WithErrorCode(ErrorCodes.TooLong);
        RuleFor(c => c.Until).Must(u => u is null || u > time.GetUtcNow()).WithErrorCode(ErrorCodes.Range);
    }
}
