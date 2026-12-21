using System.Text.Json.Serialization;

namespace Datapoint.Apiary.Proxy.Protection.SignIn;

[JsonSerializable(typeof(RouteIdentity))]
internal sealed partial class RouteSignInJsonContext : JsonSerializerContext;
