using System.Net;
using Datapoint.Apiary.Proxy.Protection;

namespace Datapoint.Apiary.Tests.Proxy.Protection;

public sealed class NetworkSetTests
{
    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7", true)]
    [InlineData("203.0.113.7", "203.0.113.8", false)]
    [InlineData("203.0.113.0/24", "203.0.113.255", true)]
    [InlineData("203.0.113.0/24", "203.0.114.0", false)]
    [InlineData("2001:db8::/64", "2001:db8::1234", true)]
    [InlineData("2001:db8::/64", "2001:db8:0:1::1", false)]
    [InlineData("203.0.113.7", "::ffff:203.0.113.7", true)]
    [InlineData("0.0.0.0/0", "198.51.100.1", true)]
    public void It_finds_addresses_inside_its_networks(string entry, string address, bool inside) =>
        Assert.Equal(inside, NetworkSet.From([entry]).Contains(IPAddress.Parse(address)));

    [Fact]
    public void Overlapping_and_touching_networks_merge()
    {
        var set = NetworkSet.From(["10.0.0.0/24", "10.0.1.0/24", "10.0.0.128/25"]);

        Assert.Equal((1, true, true, false), (set.Count, set.Contains(IPAddress.Parse("10.0.0.200")), set.Contains(IPAddress.Parse("10.0.1.9")), set.Contains(IPAddress.Parse("10.0.2.0"))));
    }

    [Fact]
    public void Entries_that_arent_addresses_are_ignored() =>
        Assert.True(NetworkSet.From(["# comment", "not an address", ""]).IsEmpty);

    [Fact]
    public void A_union_holds_every_set_s_networks()
    {
        var union = NetworkSet.Union([NetworkSet.From(["192.0.2.1"]), NetworkSet.From(["2001:db8::/32"])]);

        Assert.True(union.Contains(IPAddress.Parse("192.0.2.1")) && union.Contains(IPAddress.Parse("2001:db8:ffff::1")));
    }

    [Fact]
    public void No_address_is_never_inside() =>
        Assert.False(NetworkSet.From(["0.0.0.0/0"]).Contains(null));
}
