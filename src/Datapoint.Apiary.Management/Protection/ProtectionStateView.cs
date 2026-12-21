namespace Datapoint.Apiary.Management.Protection;

public sealed record ProtectionStateView(string Id, bool On, bool Overridden, string? Note);
