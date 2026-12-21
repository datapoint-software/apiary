using System.Globalization;
using Datapoint.Apiary.Api;
using Datapoint.Apiary.Recovery;

namespace Datapoint.Apiary.Commands;

public static class ProtectionCommand
{
    private const string Usage =
        "Usage: apiary protection under-attack --hours <1-24>\n" +
        "       apiary protection under-attack --end\n\n" +
        "Turns Under attack on or off for this replica only, until the time given or a restart.\n" +
        "Use it when the cluster can't make changes because most replicas are down; otherwise turn it on in Apiary,\n" +
        "where it applies to every replica and is audited. Run it in each replica's container.";

    public static async Task<int> RunAsync(IReadOnlyList<string> args)
    {
        if (args is ["under-attack", "--end"])
        {
            using var client = await OperatorClient.CreateAsync();
            using var response = await client.DeleteAsync("operator/protection/under-attack");
            return await ReportAsync(response, "Under attack ended for this replica.");
        }

        if (args is not ["under-attack", "--hours", var text] || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var hours) || hours is < 1 or > 24)
        {
            await Console.Error.WriteLineAsync(Usage);
            return 2;
        }

        using var operatorClient = await OperatorClient.CreateAsync();
        using var started = await operatorClient.PostAsync($"operator/protection/under-attack?hours={hours}", content: null);
        if (!started.IsSuccessStatusCode)
        {
            return await ReportAsync(started, "");
        }

        var view = (await started.Content.ReadFromJsonAsync<LocalAttackView>(ApiJson.Options))!;
        Console.WriteLine($"Under attack is on for this replica until {view.Until.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture)}, or until it restarts. Other replicas aren't affected.");
        return 0;
    }

    private static async Task<int> ReportAsync(HttpResponseMessage response, string success)
    {
        if (response.IsSuccessStatusCode)
        {
            Console.WriteLine(success);
            return 0;
        }

        await Console.Error.WriteLineAsync($"Apiary refused ({(int)response.StatusCode}): {await response.Content.ReadAsStringAsync()}");
        return 1;
    }
}
