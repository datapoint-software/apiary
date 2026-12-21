namespace Datapoint.Apiary.Cluster.Protection;

public sealed record ClientCertificates(string AuthorityPem, string Subject, DateTimeOffset Expires, string? Header);
