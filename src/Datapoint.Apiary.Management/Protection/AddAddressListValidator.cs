using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class AddAddressListValidator : AbstractValidator<AddAddressList>
{
    public AddAddressListValidator(IClusterState cluster)
    {
        RuleFor(c => c.Name).Cascade(CascadeMode.Stop)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithErrorCode(ErrorCodes.Required)
            .Must(n => n.Trim().Length <= 100).WithErrorCode(ErrorCodes.TooLong)
            .Must(_ => cluster.Current.AddressLists.Count < ProtectionLimits.MaximumAddressLists).WithErrorCode(ErrorCodes.ProtectionListsTooMany);
        RuleFor(c => c.Url).Cascade(CascadeMode.Stop)
            .Must(u => Uri.TryCreate(u?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && u.Trim().Length <= 2048).WithErrorCode(ErrorCodes.ProtectionListUrl)
            .Must(u => !cluster.Current.AddressLists.Values.Any(l => string.Equals(l.Url, u.Trim(), StringComparison.Ordinal))).WithErrorCode(ErrorCodes.ProtectionListDuplicate);
    }
}
