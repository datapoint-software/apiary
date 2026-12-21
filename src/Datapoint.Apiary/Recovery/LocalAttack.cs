namespace Datapoint.Apiary.Recovery;

public static partial class LocalAttack
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Under attack was turned on for this replica only until {Until}, from apiary protection under-attack")]
    public static partial void Started(ILogger logger, DateTimeOffset until);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Under attack for this replica only was ended from apiary protection under-attack")]
    public static partial void Ended(ILogger logger);
}
