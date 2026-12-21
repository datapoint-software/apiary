using System.Text.RegularExpressions;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public static class ProtectionRuleValidation
{
    public const int MaximumName = 100;

    public static void Rules<T>(AbstractValidator<T> validator, IClusterState cluster, TimeProvider time)
        where T : IProtectionRuleFields
    {
        validator.RuleFor(r => r.Name).Cascade(CascadeMode.Stop)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithErrorCode(ErrorCodes.Required)
            .Must(n => n.Trim().Length <= MaximumName).WithErrorCode(ErrorCodes.TooLong);
        validator.RuleFor(r => r.Path).Cascade(CascadeMode.Stop)
            .Must(p => !string.IsNullOrWhiteSpace(p)).WithErrorCode(ErrorCodes.Required)
            .Must((r, p) => r.PathMode is RulePathMode.Regex ? IsLinear(p) : p.Trim().StartsWith('/')).WithErrorCode(ErrorCodes.ProtectionRuleRegex);
        validator.RuleFor(r => r.ProjectId).Must(id => id is null || cluster.Current.Projects.ContainsKey(id.Value)).WithErrorCode(ErrorCodes.ProjectNotFound);
        validator.RuleFor(r => r.HeaderValue).Must((r, v) => string.IsNullOrWhiteSpace(r.Header) || !string.IsNullOrWhiteSpace(v)).WithErrorCode(ErrorCodes.Required);
        validator.RuleFor(r => r.Until).Must(u => u is null || u > time.GetUtcNow()).WithErrorCode(ErrorCodes.Range);
    }

    public static bool IsLinear(string pattern)
    {
        if (pattern.Length > 1000)
        {
            return false;
        }

        try
        {
            _ = new Regex(pattern, RegexOptions.NonBacktracking | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }
}
