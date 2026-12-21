using System.Buffers;
using System.Text.Json;
using Datapoint.Apiary.Cluster.Protection;
using Microsoft.AspNetCore.Http;

namespace Datapoint.Apiary.Proxy.Protection;

public static class JsonBodies
{
    private const int Chunk = 16 * 1024;
    private const int ReaderDepth = 1024;

    public static bool IsJson(string? contentType)
    {
        if (string.IsNullOrEmpty(contentType))
        {
            return false;
        }

        var semicolon = contentType.IndexOf(';', StringComparison.Ordinal);
        var media = (semicolon < 0 ? contentType : contentType[..semicolon]).Trim();
        return media.Equals("application/json", StringComparison.OrdinalIgnoreCase) || media.EndsWith("+json", StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<int> CheckAsync(HttpRequest request, JsonLimits limits, CancellationToken cancellationToken)
    {
        var maximum = (long)limits.Kilobytes * 1024;
        if (!IsJson(request.ContentType) || request.ContentLength == 0)
        {
            return StatusCodes.Status200OK;
        }

        if (request.ContentLength > maximum)
        {
            return StatusCodes.Status413PayloadTooLarge;
        }

        var body = await ReadAsync(request.Body, maximum, request.ContentLength, cancellationToken);
        if (body is null)
        {
            return StatusCodes.Status413PayloadTooLarge;
        }

        if (TooDeep(body.GetBuffer().AsSpan(0, (int)body.Length), limits.Depth))
        {
            return StatusCodes.Status400BadRequest;
        }

        request.Body = body;
        return StatusCodes.Status200OK;
    }

    public static bool TooDeep(ReadOnlySpan<byte> json, int depth)
    {
        var reader = new Utf8JsonReader(json, new JsonReaderOptions { MaxDepth = ReaderDepth, CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        try
        {
            while (reader.Read())
            {
                if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray && reader.CurrentDepth >= depth)
                {
                    return true;
                }
            }
        }
        catch (JsonException)
        {
            return reader.CurrentDepth >= depth;
        }

        return false;
    }

    private static async Task<MemoryStream?> ReadAsync(Stream source, long maximum, long? length, CancellationToken cancellationToken)
    {
        var body = new MemoryStream((int)Math.Min(length ?? Chunk, maximum));
        var buffer = ArrayPool<byte>.Shared.Rent(Chunk);
        try
        {
            int read;
            while ((read = await source.ReadAsync(buffer.AsMemory(0, Chunk), cancellationToken)) > 0)
            {
                if (body.Length + read > maximum)
                {
                    await body.DisposeAsync();
                    return null;
                }

                await body.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }
        }
        catch (BadHttpRequestException)
        {
            await body.DisposeAsync();
            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        body.Position = 0;
        return body;
    }
}
