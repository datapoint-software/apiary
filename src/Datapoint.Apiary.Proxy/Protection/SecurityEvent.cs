namespace Datapoint.Apiary.Proxy.Protection;

public sealed record SecurityEvent(
    string Reference,
    DateTimeOffset Minute,
    ProtectionOutcome Outcome,
    string Reason,
    Guid? RouteId,
    string Address,
    string Method,
    string Path,
    string? UserAgent,
    string? Country,
    long Count,
    DateTimeOffset LastAt);
