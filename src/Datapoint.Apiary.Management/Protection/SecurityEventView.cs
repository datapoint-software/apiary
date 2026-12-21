namespace Datapoint.Apiary.Management.Protection;

public sealed record SecurityEventView(
    string Reference,
    DateTimeOffset Minute,
    DateTimeOffset LastAt,
    string Outcome,
    string Reason,
    Guid? RouteId,
    string Address,
    string? Country,
    long Count,
    VisitorSupplied VisitorSupplied);
