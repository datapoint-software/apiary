namespace Datapoint.Apiary.Proxy.Protection;

public sealed record ExemptionPlan(string? Path, NetworkSet? Addresses, Checks Skips, Guid? Rule, bool All);
