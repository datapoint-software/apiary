namespace Datapoint.Apiary.Management.Protection;

public sealed record AddressListStatusView(DateTimeOffset? LoadedAt, int Entries, string? Error);
