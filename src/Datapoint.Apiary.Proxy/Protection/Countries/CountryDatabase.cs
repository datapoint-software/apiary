using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Datapoint.Apiary.Proxy.Protection.Countries;

public sealed partial class CountryDatabase
{
    public const string FileKey = "Apiary:Protection:CountryFile";
    private const long MaximumFile = 512L * 1024 * 1024;
    private readonly Lazy<MaxMindDatabase?> _database;

    public CountryDatabase(IConfiguration configuration, ILogger<CountryDatabase> logger) =>
        _database = new Lazy<MaxMindDatabase?>(() => Load(configuration[FileKey], logger), LazyThreadSafetyMode.ExecutionAndPublication);

    private CountryDatabase(MaxMindDatabase? database) => _database = new Lazy<MaxMindDatabase?>(database);

    public bool IsAvailable => _database.Value is not null;

    public static CountryDatabase From(MaxMindDatabase? database) => new(database);

    public string? CountryOf(IPAddress? address) => address is null ? null : _database.Value?.CountryOf(address);

    private static MaxMindDatabase? Load(string? path, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > MaximumFile)
            {
                LogMissing(logger, path);
                return null;
            }

            var database = MaxMindDatabase.Open(File.ReadAllBytes(path));
            LogLoaded(logger, path);
            return database;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            LogUnreadable(logger, exception, path);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Countries for protection come from {Path}")]
    private static partial void LogLoaded(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The country file {Path} doesn't exist or is over 512 MB, so country rules let every request through")]
    private static partial void LogMissing(ILogger logger, string path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The country file {Path} can't be read, so country rules let every request through")]
    private static partial void LogUnreadable(ILogger logger, Exception exception, string path);
}
