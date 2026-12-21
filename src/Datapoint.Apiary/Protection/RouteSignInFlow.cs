namespace Datapoint.Apiary.Protection;

public sealed record RouteSignInFlow(Guid RouteId, string Issuer, string State, string Nonce, string Verifier, string Next, DateTimeOffset ExpiresAt, bool Silent = false);
