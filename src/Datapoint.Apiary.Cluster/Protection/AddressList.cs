namespace Datapoint.Apiary.Cluster.Protection;

public sealed record AddressList(Guid Id, string Name, string Url, AddressListPurpose Purpose, DateTimeOffset At, string? By);
