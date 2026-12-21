using System.ComponentModel;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.add-address-list", "Adds a list of addresses downloaded over HTTPS by every replica every 6 hours, at most 10 MB. Flag only marks matching requests in Security events; Block refuses them on every route; Datacenter makes them the datacenter networks Under attack and the datacenter extra block. Apiary ships no lists: each is under its provider's terms, which adding it accepts.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record AddAddressList(
    [property: Description("A name, such as \"Spamhaus DROP\". At most 100 characters.")] string Name,
    [property: Description("The list's https URL: one address or range per line; text after # or ; is ignored.")] string Url,
    [property: Description("Flag, Block or Datacenter. Flag first, to see what a list would block.")] AddressListPurpose Purpose)
    : ICommand<Guid>;
