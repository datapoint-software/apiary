using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Datapoint.Apiary.Management.Errors;
using FluentValidation;

namespace Datapoint.Apiary.Management.Protection;

public sealed class SetRouteExtrasValidator : AbstractValidator<SetRouteExtras>
{
    public SetRouteExtrasValidator(IClusterState cluster, IProtectionEnvironment environment, TimeProvider time)
    {
        When(c => c.Countries is not null, () =>
        {
            RuleFor(c => c.Countries!.Codes).Cascade(CascadeMode.Stop)
                .Must(codes => codes.Count is > 0 and <= ProtectionLimits.MaximumCountries).WithErrorCode(ErrorCodes.Required)
                .Must(codes => codes.All(IsCountryCode)).WithErrorCode(ErrorCodes.ProtectionCountryCode)
                .Must(_ => environment.HasCountryFile).WithErrorCode(ErrorCodes.ProtectionNoCountryFile);
        });
        RuleFor(c => c.Datacenter)
            .Must(on => !on || cluster.Current.AddressLists.Values.Any(l => l.Purpose is AddressListPurpose.Datacenter))
            .WithErrorCode(ErrorCodes.ProtectionNoDatacenterList);
        RuleFor(c => c.SignIn).Must(s => s is null || cluster.Current.SingleSignOn is not null).WithErrorCode(ErrorCodes.ProtectionSignInNeedsSso);
        RuleFor(c => c.ClientCertificates).Must(c => c is null || IsAuthority(c.AuthorityPem, time.GetUtcNow())).WithErrorCode(ErrorCodes.ProtectionAuthorityInvalid);
        RuleFor(c => c.Paths).Must(p => p is null || (p.Count is > 0 and <= ProtectionLimits.MaximumPaths && p.All(IsPath))).WithErrorCode(ErrorCodes.PathInvalid);
        RuleFor(c => c.ContentSecurityPolicy).Must(p => p is null || IsPolicy(p.Policy)).WithErrorCode(ErrorCodes.ProtectionCspInvalid);
        RuleFor(c => c.Json).Must(j => j is null || (j.Depth is >= 1 and <= 256 && j.Kilobytes is >= 1 and <= 4096)).WithErrorCode(ErrorCodes.Range);
    }

    public static bool IsAuthority(string pem, DateTimeOffset now)
    {
        try
        {
            using var certificate = X509Certificate2.CreateFromPem(pem);
            var constraints = certificate.Extensions.OfType<X509BasicConstraintsExtension>().FirstOrDefault();
            return constraints is { CertificateAuthority: true } && new DateTimeOffset(certificate.NotAfter.ToUniversalTime(), TimeSpan.Zero) > now && !certificate.HasPrivateKey;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static bool IsCountryCode(string code) => code.Trim() is { Length: 2 } value && value.All(char.IsAsciiLetter);

    private static bool IsPath(string path) => path.Trim() is { Length: > 0 and <= 200 } value && value.StartsWith('/') && !value.Any(char.IsWhiteSpace);

    private static bool IsPolicy(string policy) =>
        policy.Trim() is { Length: > 0 and <= 2048 } value && !value.Contains('\n') && !value.Contains('\r');
}
