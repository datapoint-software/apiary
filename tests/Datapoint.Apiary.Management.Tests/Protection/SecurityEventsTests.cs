using Datapoint.Apiary.Management.Protection;
using Datapoint.Apiary.Management.Tests.Fakes;
using Datapoint.Apiary.Testing;
using static Datapoint.Apiary.Testing.Builders.StateBuilders;

namespace Datapoint.Apiary.Management.Tests.Protection;

public sealed class SecurityEventsTests
{
    private static readonly Guid s_route = AnId();
    private static readonly SecurityEventView s_tool = AnEvent("ap-00001", "blocked", "tools", "203.0.113.7", minutesAgo: 5);
    private static readonly SecurityEventView s_file = AnEvent("ap-00002", "wouldBlock", "files", "2001:db8::7", minutesAgo: 1) with { RouteId = s_route };

    public static TheoryData<ListSecurityEvents> FiltersForTheFile() =>
    [
        new ListSecurityEvents(Outcome: "WOULDBLOCK"),
        new ListSecurityEvents(Reason: "files"),
        new ListSecurityEvents(RouteId: s_route),
        new ListSecurityEvents(Address: " 2001:DB8::7 "),
        new ListSecurityEvents(Reference: " AP-00002 "),
    ];

    [Fact]
    public async Task The_newest_event_comes_first() =>
        Assert.Equal(["ap-00002", "ap-00001"], await ReferencesAsync(new ListSecurityEvents(), s_tool, s_file));

    [Theory]
    [MemberData(nameof(FiltersForTheFile))]
    public async Task Each_filter_keeps_only_what_it_names(ListSecurityEvents query) =>
        Assert.Equal(["ap-00002"], await ReferencesAsync(query, s_tool, s_file));

    [Fact]
    public async Task At_most_500_events_are_listed()
    {
        var events = Enumerable.Repeat(s_tool, ListSecurityEventsHandler.MaximumEvents + 1).ToArray();

        Assert.Equal(ListSecurityEventsHandler.MaximumEvents, (await ReferencesAsync(new ListSecurityEvents(), events)).Count);
    }

    [Fact]
    public void An_event_on_no_route_counts_only_for_the_cluster()
    {
        var stats = ProtectionStats.Of([s_tool with { Outcome = "wouldBlock" }, s_tool with { Outcome = "banned" }, s_tool with { Outcome = "challenged" }], bans: 0);

        Assert.Equal((2, 1), (stats.Blocked, stats.WouldBlock));
        Assert.Empty(stats.WouldBlockByRoute);
    }

    private static async Task<IReadOnlyList<string>> ReferencesAsync(ListSecurityEvents query, params SecurityEventView[] events)
    {
        var handler = new ListSecurityEventsHandler(new FakeProtectionEnvironment(events));
        var found = await handler.HandleAsync(query, TestContext.Current.CancellationToken);
        return [.. found.Select(e => e.Reference)];
    }

    private static SecurityEventView AnEvent(string reference, string outcome, string reason, string address, int minutesAgo)
    {
        var at = TestClock.Now.AddMinutes(-minutesAgo);
        return new(reference, at, at, outcome, reason, null, address, null, 1, new VisitorSupplied("GET", "/", null));
    }
}
