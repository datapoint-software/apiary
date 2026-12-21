namespace Datapoint.Apiary.Cluster.Protection;

public sealed record CountryRule(CountryMode Mode, IReadOnlyList<string> Codes);
