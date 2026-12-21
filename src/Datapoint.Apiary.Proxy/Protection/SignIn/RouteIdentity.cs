namespace Datapoint.Apiary.Proxy.Protection.SignIn;

public sealed record RouteIdentity(string Host, Guid RouteId, string Email, string Name, IReadOnlyList<string> Groups, long Expires);
