using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Management.Protection;

public sealed record AddressListView(Guid Id, string Name, string Url, AddressListPurpose Purpose, DateTimeOffset At, string? By, DateTimeOffset? LoadedAt, int Entries, string? Error);
