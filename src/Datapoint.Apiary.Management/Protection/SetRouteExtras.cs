using System.ComponentModel;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.set-extras", "Sets an HTTP route's protection extras, which apply at any level, even Off. Each one left null is turned off. countries allows or blocks visitors by country (needs the country file); datacenter blocks datacenter networks (needs an address list of that kind); signIn asks visitors to sign in with the cluster's single sign-on first; clientCertificates asks for a certificate from the given authority; paths serves only these path prefixes; contentSecurityPolicy adds the header; json limits the depth and size of JSON request bodies.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Operator)]
public sealed record SetRouteExtras(
    [property: Description("The route's id.")] Guid RouteId,
    [property: Description("Allow or Block, with ISO 3166 country codes such as PT and ES.")] CountryRule? Countries = null,
    [property: Description("Block datacenter networks.")] bool Datacenter = false,
    [property: Description("Ask visitors to sign in first.")] SignInSettings? SignIn = null,
    [property: Description("Ask for a client certificate.")] ClientCertificatesSettings? ClientCertificates = null,
    [property: Description("Only these path prefixes, each starting with /; everything else gets a 404.")] IReadOnlyList<string>? Paths = null,
    [property: Description("A Content-Security-Policy to add, and whether it only reports.")] ContentSecurityPolicy? ContentSecurityPolicy = null,
    [property: Description("Most nesting (1 to 256) and size in KB (1 to 4096) of JSON request bodies.")] JsonLimits? Json = null)
    : ICommand;
