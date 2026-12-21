namespace Datapoint.Apiary.Management.Protection;

public sealed record ClientCertificatesView(string Subject, DateTimeOffset Expires, string? Header, string AuthorityPem);
