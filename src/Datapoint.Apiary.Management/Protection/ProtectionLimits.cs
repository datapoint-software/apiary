using System.Net;
using System.Net.Sockets;

namespace Datapoint.Apiary.Management.Protection;

public static class ProtectionLimits
{
    public const int MaximumNote = 200;
    public const int MaximumExceptions = 50;
    public const int MaximumAddresses = 100;
    public const int MaximumDenyEntries = 10_000;
    public const int MaximumAddressLists = 20;
    public const int MaximumPaths = 50;
    public const int MaximumCountries = 250;
    public const int MaximumBanHours = 24 * 30;

    public static bool IsAttackHours(int hours) => hours is 1 or 6 or 24;

    public static string? Note(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    public static bool IsBanNetwork(string? network)
    {
        if (string.IsNullOrWhiteSpace(network))
        {
            return false;
        }

        var text = network.Trim();
        if (IPAddress.TryParse(text, out var address) && !text.Contains('/'))
        {
            return address.AddressFamily == AddressFamily.InterNetwork;
        }

        return IPNetwork.TryParse(text, out var range) && range.BaseAddress.ToString() + "/" + range.PrefixLength == text
            && (range.BaseAddress.AddressFamily == AddressFamily.InterNetwork ? range.PrefixLength is 24 or 32 : range.PrefixLength == 64);
    }

    public static bool IsEverything(string range) =>
        IPNetwork.TryParse(range.Trim(), out var network) && network.PrefixLength == 0;
}
