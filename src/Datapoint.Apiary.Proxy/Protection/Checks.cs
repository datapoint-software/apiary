namespace Datapoint.Apiary.Proxy.Protection;

[Flags]
public enum Checks : long
{
    None = 0,
    Fingerprints = 1L << 0,
    Headers = 1L << 1,
    Frames = 1L << 2,
    CrossOrigin = 1L << 3,
    Cookies = 1L << 4,
    Errors = 1L << 5,
    Files = 1L << 6,
    Methods = 1L << 7,
    StandardMethods = 1L << 8,
    Http10 = 1L << 9,
    Tools = 1L << 10,
    Scanners = 1L << 11,
    Logins = 1L << 12,
    Rate = 1L << 13,
    Concurrency = 1L << 14,
    Scripted = 1L << 15,
    FakeBots = 1L << 16,
    AiCrawlers = 1L << 17,
    Fingerprint = 1L << 18,
    Challenge = 1L << 19,
    Datacenter = 1L << 20,
    Signatures = 1L << 21,
    Injection = 1L << 22,
    Rules = 1L << 23,
    All = (1L << 24) - 1,
}
