using System.Collections.Frozen;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Routes;
using Datapoint.Apiary.Cluster.State;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed class ProtectionPlans(IClusterState cluster, TimeProvider time, LocalUnderAttack local, AddressListCache lists)
{
    private static readonly TimeSpan s_expiryGranularity = TimeSpan.FromSeconds(30);
    private readonly Lock _gate = new();
    private ProtectionSnapshot _snapshot = ProtectionSnapshot.Empty;

    public ProtectionSnapshot Current()
    {
        var snapshot = Volatile.Read(ref _snapshot);
        var state = cluster.Current;
        if (snapshot.Index == state.Index && time.GetUtcNow() < snapshot.ValidUntil && snapshot.ListsVersion == lists.Version && snapshot.LocalVersion == local.Version)
        {
            return snapshot;
        }

        if (snapshot.Index >= 0 && !_gate.TryEnter())
        {
            return snapshot;
        }

        if (snapshot.Index < 0)
        {
            _gate.Enter();
        }

        try
        {
            var built = Build(state, time.GetUtcNow(), local.Current, local.Version, lists);
            Volatile.Write(ref _snapshot, built);
            return built;
        }
        finally
        {
            _gate.Exit();
        }
    }

    public static ProtectionSnapshot Build(ApiaryState state, DateTimeOffset now, UnderAttack? localAttack, int localVersion, AddressListCache lists)
    {
        var validUntil = now + TimeSpan.FromHours(1);
        var rules = CompiledRules(state, now, ref validUntil);
        var routes = new Dictionary<Guid, RoutePlan>(state.Routes.Count);
        foreach (var route in state.Routes.Values)
        {
            var effective = ProtectionResolver.For(state, route, now, localAttack);
            validUntil = Earlier(validUntil, effective.Attack?.Until);
            routes[route.Id] = Plan(route, effective, Rules(rules, route.ProjectId));
        }

        var bans = ActiveBans(state, now, ref validUntil);
        var deny = ActiveDenials(state, now, ref validUntil);
        return new ProtectionSnapshot
        {
            Index = state.Index,
            ValidUntil = validUntil,
            ListsVersion = lists.Version,
            LocalVersion = localVersion,
            Routes = routes.ToFrozenDictionary(),
            Deny = NetworkSet.From(deny),
            Bans = NetworkSet.From(bans),
            Blocked = Merged(state, lists, AddressListPurpose.Block),
            Flagged = Merged(state, lists, AddressListPurpose.Flag),
            Datacenters = Merged(state, lists, AddressListPurpose.Datacenter),
            HasDatacenters = state.AddressLists.Values.Any(l => l.Purpose is AddressListPurpose.Datacenter),
        };
    }

    private static Dictionary<Guid, List<RulePlan>> CompiledRules(ApiaryState state, DateTimeOffset now, ref DateTimeOffset validUntil)
    {
        var rules = new Dictionary<Guid, List<RulePlan>>();
        foreach (var rule in state.ProtectionRules.Values)
        {
            if (!rule.IsActive(now) || RulePlan.Compile(rule) is not { } plan)
            {
                continue;
            }

            validUntil = Earlier(validUntil, rule.Until);
            var scope = rule.ProjectId ?? Guid.Empty;
            (rules.TryGetValue(scope, out var list) ? list : rules[scope] = []).Add(plan);
        }

        return rules;
    }

    private static List<string> ActiveBans(ApiaryState state, DateTimeOffset now, ref DateTimeOffset validUntil)
    {
        var bans = new List<string>(state.Bans.Count);
        foreach (var ban in state.Bans.Values)
        {
            if (!ban.IsActive(now))
            {
                continue;
            }

            bans.Add(ban.Network);
            validUntil = Earlier(validUntil, Later(ban.Until, now + s_expiryGranularity));
        }

        return bans;
    }

    private static List<string> ActiveDenials(ApiaryState state, DateTimeOffset now, ref DateTimeOffset validUntil)
    {
        var deny = new List<string>(state.DenyList.Count);
        foreach (var entry in state.DenyList.Values)
        {
            if (entry.Until is { } until && until <= now)
            {
                continue;
            }

            deny.Add(entry.Range);
            validUntil = Earlier(validUntil, entry.Until);
        }

        return deny;
    }

    private static RoutePlan Plan(Route route, EffectiveProtection effective, List<RulePlan> rules)
    {
        var exemptions = new List<ExemptionPlan>(effective.Route.Exceptions.Count);
        foreach (var exemption in effective.Route.Exceptions)
        {
            exemptions.Add(Exemption(exemption));
        }

        return new RoutePlan
        {
            RouteId = route.Id,
            Level = effective.Level,
            Monitor = effective.Monitoring,
            On = CheckIds.On(effective),
            Exemptions = exemptions,
            Rules = rules,
            Extras = effective.Route.Extras,
            Scope = $"protection:{route.Id:N}",
            Authority = effective.Route.Extras.ClientCertificates is { } certificates ? ClientCertificateCheck.Authority(certificates.AuthorityPem) : null,
        };
    }

    private static ExemptionPlan Exemption(ProtectionExemption exemption)
    {
        var all = string.Equals(exemption.Skip, ProtectionExemption.SkipAll, StringComparison.Ordinal);
        Guid? rule = exemption.Skip.StartsWith(ProtectionExemption.RulePrefix, StringComparison.Ordinal) && Guid.TryParse(exemption.Skip.AsSpan(ProtectionExemption.RulePrefix.Length), out var id) ? id : null;
        var skips = all ? Checks.All : rule is null ? CheckIds.Of(exemption.Skip) : Checks.None;
        return exemption.Kind is ExceptionKind.Path
            ? new ExemptionPlan(exemption.Path, null, skips, rule, all)
            : new ExemptionPlan(null, NetworkSet.From(exemption.Addresses ?? []), skips, rule, all);
    }

    private static List<RulePlan> Rules(Dictionary<Guid, List<RulePlan>> rules, Guid projectId)
    {
        var cluster = rules.GetValueOrDefault(Guid.Empty) ?? [];
        return rules.TryGetValue(projectId, out var project) ? [.. cluster, .. project] : cluster;
    }

    private static NetworkSet Merged(ApiaryState state, AddressListCache lists, AddressListPurpose purpose)
    {
        var sets = state.AddressLists.Values.Where(l => l.Purpose == purpose).Select(l => lists.SetOf(l.Id)).Where(s => !s.IsEmpty).ToList();
        return sets.Count switch
        {
            0 => NetworkSet.Empty,
            1 => sets[0],
            _ => NetworkSet.Union(sets),
        };
    }

    private static DateTimeOffset Earlier(DateTimeOffset current, DateTimeOffset? other) => other is { } value && value < current ? value : current;

    private static DateTimeOffset Later(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;
}
