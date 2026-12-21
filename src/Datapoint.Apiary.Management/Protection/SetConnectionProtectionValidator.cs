using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class SetConnectionProtectionValidator : AbstractValidator<SetConnectionProtection>
{
    public SetConnectionProtectionValidator()
    {
        RuleFor(c => c.HeaderTimeoutSeconds).InclusiveBetween(1, 120).WithErrorCode(ErrorCodes.Range);
        RuleFor(c => c.MinimumBytesPerSecond).InclusiveBetween(0, 100_000).WithErrorCode(ErrorCodes.Range);
        RuleFor(c => c.ConnectionsPerAddress).InclusiveBetween(10, 100_000).WithErrorCode(ErrorCodes.Range);
        RuleFor(c => c.StreamsPerConnection).InclusiveBetween(10, 1000).WithErrorCode(ErrorCodes.Range);
        RuleFor(c => c.HeaderKilobytes).InclusiveBetween(8, 128).WithErrorCode(ErrorCodes.Range);
    }
}
