namespace Datapoint.Apiary.Cluster.Protection;

public sealed record RouteExtras
{
    public static RouteExtras None { get; } = new();

    public CountryRule? Countries { get; init; }

    public bool Datacenter { get; init; }

    public SignInGate? SignIn { get; init; }

    public ClientCertificates? ClientCertificates { get; init; }

    public IReadOnlyList<string>? Paths { get; init; }

    public ContentSecurityPolicy? ContentSecurityPolicy { get; init; }

    public JsonLimits? Json { get; init; }
}
