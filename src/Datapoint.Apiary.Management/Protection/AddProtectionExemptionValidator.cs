using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Validation;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class AddProtectionExemptionValidator : AbstractValidator<AddProtectionExemption>
{
    public AddProtectionExemptionValidator(IClusterState cluster)
    {
        RuleFor(c => c.RouteId)
            .Must(id => (cluster.Current.Routes.GetValueOrDefault(id)?.Protection?.Exceptions.Count ?? 0) < ProtectionLimits.MaximumExceptions)
            .WithErrorCode(ErrorCodes.ProtectionExceptionsTooMany);
        RuleFor(c => c.Skip).Must(IsSkip).WithErrorCode(ErrorCodes.ProtectionUnknown);
        RuleFor(c => c.Note).Cascade(CascadeMode.Stop)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithErrorCode(ErrorCodes.Required)
            .Must(n => n.Trim().Length <= ProtectionLimits.MaximumNote).WithErrorCode(ErrorCodes.TooLong);
        When(c => c.Kind is ExceptionKind.Path, () =>
            RuleFor(c => c.Path).Must(p => p is { } path && path.Trim().StartsWith('/') && !path.Trim().Contains(' ', StringComparison.Ordinal)).WithErrorCode(ErrorCodes.PathInvalid));
        When(c => c.Kind is ExceptionKind.Addresses, () =>
        {
            RuleFor(c => c.Addresses).Cascade(CascadeMode.Stop)
                .Must(a => a is { Count: > 0 }).WithErrorCode(ErrorCodes.Required)
                .Must(a => a!.Count <= ProtectionLimits.MaximumAddresses).WithErrorCode(ErrorCodes.ProtectionAddressesTooMany)
                .Must(a => a!.All(entry => RuleExtensions.IsIpRange(entry.Trim()))).WithErrorCode(ErrorCodes.IpRangeInvalid);
        });
    }

    private static bool IsSkip(string skip)
    {
        var value = skip?.Trim() ?? "";
        return value == ProtectionExemption.SkipAll
            || ProtectionCatalog.IsKnown(value)
            || (value.StartsWith(ProtectionExemption.RulePrefix, StringComparison.Ordinal) && Guid.TryParse(value.AsSpan(ProtectionExemption.RulePrefix.Length), out _));
    }
}
