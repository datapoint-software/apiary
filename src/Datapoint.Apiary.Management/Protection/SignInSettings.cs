using System.ComponentModel;

namespace Datapoint.Apiary.Management.Protection;

public sealed record SignInSettings(
    [property: Description("Groups from the identity provider allowed in. Empty lets in anyone who signs in.")] IReadOnlyList<string> Groups,
    [property: Description("Whether the app gets X-Apiary-User-Email, X-Apiary-User-Name and X-Apiary-User-Groups.")] bool SendIdentity);
