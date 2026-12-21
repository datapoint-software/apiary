using System.ComponentModel;

namespace Datapoint.Apiary.Management.Protection;

public sealed record ClientCertificatesSettings(
    [property: Description("The certificate authority that issues the clients' certificates, in PEM. Only its public certificate, never a private key.")] string AuthorityPem,
    [property: Description("A request header that carries the client certificate's subject to the app, such as X-Client-Subject, or null for none.")] string? Header = null);
