using System.Diagnostics;
using System.Diagnostics.Metrics;
using Datapoint.Apiary.Proxy.Telemetry;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ProtectionMetrics
{
    private readonly Counter<long> _requests;
    private readonly Counter<long> _bans;
    private readonly Counter<long> _errors;

    public ProtectionMetrics(IMeterFactory meters)
    {
        var meter = meters.Create(ProxyMetrics.MeterName);
        _requests = meter.CreateCounter<long>("apiary.protection.requests", "{request}", "Requests protection blocked, would have blocked, challenged or let through by an exception, by result, reason and route.");
        _bans = meter.CreateCounter<long>("apiary.protection.bans", "{ban}", "Addresses and networks banned by protection, by reason.");
        _errors = meter.CreateCounter<long>("apiary.protection.errors", "{error}", "Checks that failed and let the request through.");
    }

    public void Request(ProtectionOutcome outcome, string reason, Guid? routeId) =>
        _requests.Add(1, new TagList { { "apiary.protection.result", outcome.ToString() }, { "apiary.protection.reason", reason }, { "apiary.route.id", routeId?.ToString() } });

    public void Ban(string reason) => _bans.Add(1, new KeyValuePair<string, object?>("apiary.protection.reason", reason));

    public void Error() => _errors.Add(1);
}
