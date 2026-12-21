using System.ComponentModel;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.Users;
using Datapoint.Apiary.Management.Authorization;
using Datapoint.Mediator;

namespace Datapoint.Apiary.Management.Protection;

[Action("protection.update-rule", "Changes a protection rule. Every field is replaced.")]
[Api]
[ModelContextProtocol]
[RequiresRole(Role.Administrator)]
public sealed record UpdateProtectionRule(
    [property: Description("The rule's id, from protection.list-rules.")] Guid Id,
    [property: Description("A name for the rule, at most 100 characters.")] string Name,
    [property: Description("Prefix or Regex. Regular expressions run in linear time; lookarounds and backreferences are refused.")] RulePathMode PathMode,
    [property: Description("The path prefix, starting with /, or the regular expression.")] string Path,
    [property: Description("Block, Ban or Challenge.")] RuleAction Action,
    [property: Description("Only log what it would do, without doing it.")] bool Monitor = false,
    [property: Description("Only this project's routes, or null for every route.")] Guid? ProjectId = null,
    [property: Description("Only this method, such as POST, or null for any.")] string? Method = null,
    [property: Description("A request header to look at, such as User-Agent, or null.")] string? Header = null,
    [property: Description("Text the header must contain, ignoring case.")] string? HeaderValue = null,
    [property: Description("When the rule stops, or null to keep it.")] DateTimeOffset? Until = null)
    : ICommand, IProtectionRuleFields;
