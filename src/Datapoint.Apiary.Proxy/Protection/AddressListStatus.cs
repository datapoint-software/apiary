namespace Datapoint.Apiary.Proxy.Protection;

public sealed record AddressListStatus(Guid ListId, DateTimeOffset? LoadedAt, int Entries, string? Error, DateTimeOffset? FailedAt);
