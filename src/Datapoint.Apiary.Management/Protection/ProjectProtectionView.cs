using Datapoint.Apiary.Cluster.Protection;

namespace Datapoint.Apiary.Management.Protection;

public sealed record ProjectProtectionView(Guid ProjectId, string Name, ProtectionLevel? Level, ProtectionMode? Mode, UnderAttack? Attack);
