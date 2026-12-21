using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed partial class ProtectionEvents(TimeProvider time, ILogger<ProtectionEvents> logger)
{
    public const int MaximumGroups = 100_000;
    public const int MaximumText = 256;
    public static readonly TimeSpan Kept = TimeSpan.FromHours(24);
    private readonly ConcurrentDictionary<Key, Group> _groups = new();
    private long _dropped;

    public long Dropped => Interlocked.Read(ref _dropped);

    public string Record(ProtectionOutcome outcome, string reason, Guid? routeId, IPAddress? address, string method, string path, string? userAgent, string? country = null)
    {
        var now = time.GetUtcNow();
        var minute = new DateTimeOffset(now.Ticks - (now.Ticks % TimeSpan.TicksPerMinute), TimeSpan.Zero);
        var key = new Key(minute, outcome, reason, routeId, address);
        if (!_groups.TryGetValue(key, out var group))
        {
            if (_groups.Count >= MaximumGroups)
            {
                Interlocked.Increment(ref _dropped);
                return NewReference();
            }

            group = _groups.GetOrAdd(key, _ => new Group(NewReference(), Trim(method), Trim(path), userAgent is null ? null : Trim(userAgent), country, now));
        }

        if (group.Hit(now) == 1)
        {
            LogEvent(outcome, reason, routeId, address, group.Method, group.Path, group.UserAgent, group.Reference);
        }

        return group.Reference;
    }

    public IReadOnlyList<SecurityEvent> Snapshot()
    {
        var events = new List<SecurityEvent>(_groups.Count);
        foreach (var (key, group) in _groups)
        {
            events.Add(new SecurityEvent(group.Reference, key.Minute, key.Outcome, key.Reason, key.RouteId, key.Address?.ToString() ?? "", group.Method, group.Path, group.UserAgent, group.Country, group.Count, group.LastAt));
        }

        return events;
    }

    public void Prune()
    {
        var cutoff = time.GetUtcNow() - Kept;
        foreach (var key in _groups.Keys)
        {
            if (key.Minute < cutoff)
            {
                _groups.TryRemove(key, out _);
            }
        }
    }

    private static string NewReference() => "ap-" + RandomNumberGenerator.GetInt32(0x100000).ToString("x5", CultureInfo.InvariantCulture);

    private static string Trim(string text) => text.Length <= MaximumText ? text : text[..MaximumText];

    [LoggerMessage(EventName = "SecurityEvent", Level = LogLevel.Information, Message = "Protection {Outcome} a request for {Reason} on route {RouteId} from {Address}: {Method} {Path}, user agent {UserAgent}, reference {Reference}")]
    private partial void LogEvent(ProtectionOutcome outcome, string reason, Guid? routeId, IPAddress? address, string method, string path, string? userAgent, string reference);

    private readonly record struct Key(DateTimeOffset Minute, ProtectionOutcome Outcome, string Reason, Guid? RouteId, IPAddress? Address);

    private sealed class Group(string reference, string method, string path, string? userAgent, string? country, DateTimeOffset at)
    {
        private long _count;
        private long _lastTicks = at.UtcTicks;

        public string Reference { get; } = reference;

        public string Method { get; } = method;

        public string Path { get; } = path;

        public string? UserAgent { get; } = userAgent;

        public string? Country { get; } = country;

        public long Count => Interlocked.Read(ref _count);

        public DateTimeOffset LastAt => new(Interlocked.Read(ref _lastTicks), TimeSpan.Zero);

        public long Hit(DateTimeOffset now)
        {
            Interlocked.Exchange(ref _lastTicks, now.UtcTicks);
            return Interlocked.Increment(ref _count);
        }
    }
}
