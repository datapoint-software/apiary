using System.Net;
using Datapoint.Apiary.Proxy.RateLimits;
using Datapoint.Apiary.Testing;

namespace Datapoint.Apiary.Tests.Proxy;

public sealed class ClientRateLimiterTests
{
    private const string Scope = "route";
    private static readonly IPAddress s_client = IPAddress.Parse("203.0.113.9");
    private static readonly TimeSpan s_minute = TimeSpan.FromMinutes(1);

    [Fact]
    public void Allows_the_limit_at_once()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake());

        var allowed = Times(3, () => limiter.TryAcquire(Scope, s_client, 3, out _));

        Assert.Equal(3, allowed);
    }

    [Fact]
    public void Refuses_the_request_after_the_limit_and_says_when_to_retry()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake());
        Times(3, () => limiter.TryAcquire(Scope, s_client, 3, out _));

        var allowed = limiter.TryAcquire(Scope, s_client, 3, out var retryAfter);

        Assert.Equal((false, TimeSpan.FromSeconds(20)), (allowed, retryAfter));
    }

    [Fact]
    public void Allows_one_more_request_each_period_divided_by_the_limit()
    {
        var clock = TestClock.Fake();
        var limiter = new ClientRateLimiter(clock);
        Times(3, () => limiter.TryAcquire(Scope, s_client, 3, out _));

        clock.Advance(TimeSpan.FromSeconds(20));

        Assert.Equal((true, false), (limiter.TryAcquire(Scope, s_client, 3, out _), limiter.TryAcquire(Scope, s_client, 3, out _)));
    }

    [Fact]
    public void Counts_every_address_of_an_ipv6_network_as_one_client()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake());
        limiter.TryAcquire(Scope, IPAddress.Parse("2001:db8:1:2::1"), 1, s_minute, out _);

        var allowed = limiter.TryAcquire(Scope, IPAddress.Parse("2001:db8:1:2:ffff::9"), 1, s_minute, out _);

        Assert.False(allowed);
    }

    [Fact]
    public void Counts_ipv6_networks_apart()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake());
        limiter.TryAcquire(Scope, IPAddress.Parse("2001:db8:1:2::1"), 1, s_minute, out _);

        var allowed = limiter.TryAcquire(Scope, IPAddress.Parse("2001:db8:1:3::1"), 1, s_minute, out _);

        Assert.True(allowed);
    }

    [Fact]
    public void Counts_an_ipv4_mapped_address_as_its_ipv4_address()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake());
        limiter.TryAcquire(Scope, s_client, 1, s_minute, out _);

        var allowed = limiter.TryAcquire(Scope, s_client.MapToIPv6(), 1, s_minute, out _);

        Assert.False(allowed);
    }

    [Fact]
    public void Counts_scopes_apart()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake());
        limiter.TryAcquire("password:a", s_client, 1, s_minute, out _);

        var allowed = limiter.TryAcquire("password:b", s_client, 1, s_minute, out _);

        Assert.True(allowed);
    }

    [Fact]
    public void Starts_over_when_the_limit_changes()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake());
        limiter.TryAcquire(Scope, s_client, 1, s_minute, out _);

        var allowed = limiter.TryAcquire(Scope, s_client, 2, s_minute, out _);

        Assert.True(allowed);
    }

    [Fact]
    public void Allows_a_request_without_an_address()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake());
        limiter.TryAcquire(Scope, null, 1, s_minute, out _);

        var allowed = limiter.TryAcquire(Scope, null, 1, s_minute, out _);

        Assert.True(allowed);
    }

    [Fact]
    public void Keeps_a_limited_client_while_many_other_addresses_arrive()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake(), sets: 1);
        Times(5, () => limiter.TryAcquire("password:a", s_client, 5, TimeSpan.FromMinutes(5), out _));
        Times(1000, AnotherAddress(limiter));

        var allowed = limiter.TryAcquire("password:a", s_client, 5, TimeSpan.FromMinutes(5), out _);

        Assert.False(allowed);
    }

    [Fact]
    public void Allocates_nothing_per_request()
    {
        var limiter = new ClientRateLimiter(TestClock.Fake());
        var client = IPAddress.Parse("2001:db8:1:2::1");
        bool Acquire() => limiter.TryAcquire(Scope, client, 1_000_000, out _);
        Func<bool> acquire = Acquire;
        Times(100, acquire);
        var before = GC.GetAllocatedBytesForCurrentThread();

        Times(1000, acquire);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static Func<bool> AnotherAddress(ClientRateLimiter limiter)
    {
        var addresses = Enumerable.Range(1, 1000).Select(n => new IPAddress([198, 51, (byte)(n / 256), (byte)(n % 256)])).ToArray();
        var next = 0;
        return () => limiter.TryAcquire(Scope, addresses[next++ % addresses.Length], 600, s_minute, out _);
    }

    private static int Times(int count, Func<bool> acquire)
    {
        var allowed = 0;
        for (var attempt = 0; attempt < count; attempt++)
        {
            allowed += acquire() ? 1 : 0;
        }

        return allowed;
    }
}
