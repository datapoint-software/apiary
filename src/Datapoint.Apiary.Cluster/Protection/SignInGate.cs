namespace Datapoint.Apiary.Cluster.Protection;

public sealed record SignInGate(IReadOnlyList<string> Groups, bool SendIdentity, string CookieKey);
