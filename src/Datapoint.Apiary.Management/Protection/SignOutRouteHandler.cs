using System.Security.Cryptography;
using Datapoint.Apiary.Management.Errors;
using Datapoint.Apiary.Management.Transactions;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

public sealed class SignOutRouteHandler(StateTransaction transaction) : ICommandHandler<SignOutRoute>
{
    public ValueTask HandleAsync(SignOutRoute command, CancellationToken cancellationToken = default) =>
        RouteProtectionChanges.Change(transaction, command.RouteId, p => p.Extras.SignIn is { } signIn
            ? p with { Extras = p.Extras with { SignIn = signIn with { CookieKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) } } }
            : throw ActionFailedException.Invalid(ErrorCodes.ProtectionSignInOff));
}
