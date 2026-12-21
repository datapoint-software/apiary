using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Stacks;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class SetRouteProtectionValidator : AbstractValidator<SetRouteProtection>
{
    public SetRouteProtectionValidator(IClusterState cluster) =>
        RuleFor(c => c.Level)
            .Must((command, level) => cluster.Current.Routes.GetValueOrDefault(command.RouteId) is not { Stack: { } source } route
                || !source.Sets(StackFields.Protection)
                || level == route.Protection?.Level)
            .WithErrorCode(ErrorCodes.RouteDeclaredInStack);
}
