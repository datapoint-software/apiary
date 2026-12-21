using System.Text;
using Datapoint.Apiary.Cluster.Protection;
using Datapoint.Apiary.Cluster.State;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Datapoint.Apiary.Proxy.Protection;

public sealed partial class AddressListDownloads(IClusterState cluster, AddressListCache cache, TimeProvider time, ILogger<AddressListDownloads> logger) : BackgroundService
{
    public const int MaximumBytes = 10 * 1024 * 1024;
    public const int MaximumEntries = 500_000;
    public static readonly TimeSpan Every = TimeSpan.FromHours(6);
    private static readonly TimeSpan s_check = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan s_retry = TimeSpan.FromMinutes(15);
    private readonly Dictionary<Guid, (string Url, DateTimeOffset Next)> _schedule = [];
    private readonly HttpClient _client = new(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(10) }) { Timeout = TimeSpan.FromMinutes(1) };

    public static IReadOnlyList<string> Parse(string text)
    {
        var entries = new List<string>();
        foreach (var range in text.AsSpan().EnumerateLines())
        {
            var line = range;
            var comment = line.IndexOfAny('#', ';');
            if (comment >= 0)
            {
                line = line[..comment];
            }

            line = line.Trim();
            if (line.IsEmpty)
            {
                continue;
            }

            var space = line.IndexOfAny(' ', '\t', ',');
            entries.Add((space < 0 ? line : line[..space]).ToString());
            if (entries.Count >= MaximumEntries)
            {
                break;
            }
        }

        return entries;
    }

    public override void Dispose()
    {
        _client.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            foreach (var list in Due())
            {
                await DownloadAsync(list, stoppingToken);
            }

            await Task.Delay(s_check, time, stoppingToken);
        }
    }

    private List<AddressList> Due()
    {
        var lists = cluster.Current.AddressLists;
        foreach (var id in _schedule.Keys.Where(id => !lists.ContainsKey(id)).ToList())
        {
            _schedule.Remove(id);
            cache.Forget(id);
        }

        var now = time.GetUtcNow();
        return [.. lists.Values.Where(l => !_schedule.TryGetValue(l.Id, out var scheduled) || scheduled.Url != l.Url || scheduled.Next <= now)];
    }

    private async Task DownloadAsync(AddressList list, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        try
        {
            var text = await FetchAsync(list.Url, cancellationToken);
            var set = NetworkSet.From(Parse(text));
            cache.Loaded(list.Id, set, now);
            _schedule[list.Id] = (list.Url, now + Every);
            LogLoaded(list.Name, set.Count);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or InvalidDataException or UriFormatException)
        {
            cache.Failed(list.Id, exception.Message, now);
            _schedule[list.Id] = (list.Url, now + s_retry);
            LogFailed(exception, list.Name);
        }
    }

    private async Task<string> FetchAsync(string url, CancellationToken cancellationToken)
    {
        var uri = new Uri(url);
        if (uri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidDataException("Address lists are downloaded over HTTPS only.");
        }

        using var response = await _client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaximumBytes)
        {
            throw new InvalidDataException("The list is larger than 10 MB.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaximumBytes)
            {
                throw new InvalidDataException("The list is larger than 10 MB.");
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Loaded the address list {Name}, with {Count} networks")]
    private partial void LogLoaded(string name, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't download the address list {Name}; using the last copy, if any")]
    private partial void LogFailed(Exception exception, string name);
}
