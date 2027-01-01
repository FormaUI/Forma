namespace Forma.Framework.JavaScript.Interop;

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Microsoft.JSInterop;

/// <summary>A value the browser sent .NET through the transfer: inline, or a stream of its bytes.</summary>
/// <remarks>
/// The browser half carries a value inline while the call carrying it fits its budget, and past it as a JavaScript-to-.NET
/// stream, which Blazor sends in chunks under the hub's message limit: a text's own UTF-8 bytes, or any other value's
/// JSON. A read names the size its receiver accepts, in bytes, which decides both an inline value and a stream, so a
/// stream's own default limit never applies. The stream's reference is released once its stream has been read, since
/// WebAssembly pulls each chunk through it, and a stream refused or discarded is released unread. A value that can't be
/// read is refused as one too large is: a transfer carrying no value, a text escaping half a surrogate pair, or a value
/// that isn't what its receiver reads it as, a number past what a double holds among them. A browser's JSON writes every
/// number as a number, so a value is read with strict number handling whatever its receiver's contract allows, and a text
/// such as <c>"Infinity"</c> never reads as a number.
/// </remarks>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)]
public sealed class JSTransfer
{
    // The bytes a read of a stream asks for at once. A web view and WebAssembly pull each read through the runtime, a web view's
    // in a round trip of its own, so a stream is read in pieces of this size rather than a reader's default kilobyte.
    private const int PieceLength = 64 * 1024;

    // The options of each contract a value is read through, with strict number handling.
    private static readonly ConditionalWeakTable<JsonSerializerOptions, JsonSerializerOptions> StrictOptions = [];

    /// <summary>The value, where it travelled inline.</summary>
    [JsonPropertyName("value")]
    public JsonElement Value { get; init; }

    /// <summary>The stream of the value's bytes, where it travelled past the budget.</summary>
    [JsonPropertyName("stream")]
    public IJSStreamReference? Stream { get; init; }

    /// <summary>Whether <see cref="Stream"/> carries a text's own bytes rather than a value's JSON.</summary>
    [JsonPropertyName("text")]
    public bool IsText { get; init; }

    /// <summary>Reads <paramref name="value"/>, JSON the browser sent, as a <typeparamref name="TValue"/>.</summary>
    /// <typeparam name="TValue">The type the receiver reads the value as.</typeparam>
    /// <param name="value">The JSON.</param>
    /// <param name="typeInfo">The JSON contract of <typeparamref name="TValue"/>.</param>
    /// <returns>The value, which is <see langword="null"/> where the browser sent null.</returns>
    /// <exception cref="JSTransferException">The value isn't a <typeparamref name="TValue"/>, holds a number past what a double holds, or holds a number as text.</exception>
    public static TValue? Deserialize<TValue>(JsonElement value, JsonTypeInfo<TValue> typeInfo)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        if (!HasOnlyFiniteNumbers(value))
        {
            throw JSTransferException.Malformed();
        }

        try
        {
            return value.Deserialize(GetStrictTypeInfo(typeInfo));
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            throw JSTransferException.Malformed(ex);
        }
    }

    /// <summary>Reads the text the transfer carries, at most <paramref name="maximumLength"/> bytes of UTF-8.</summary>
    /// <param name="maximumLength">The size the receiver accepts, in bytes.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The text, which is <see langword="null"/> where the browser sent nothing or a value other than a text.</returns>
    /// <exception cref="JSTransferException">The text is longer than the receiver accepts, can't be read, or its stream broke.</exception>
    public async ValueTask<string?> ReadTextAsync(long maximumLength, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumLength);

        if (Stream is null)
        {
            var text = GetText(Value);

            return text is null || Encoding.UTF8.GetByteCount(text) <= maximumLength
                ? text
                : throw JSTransferException.Refused(Encoding.UTF8.GetByteCount(text), maximumLength);
        }

        if (!IsText)
        {
            return GetText(await ReadJsonAsync(maximumLength, cancellationToken).ConfigureAwait(false));
        }

        return await ReadStreamAsync(maximumLength, DecodeText, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads the value the transfer carries as JSON, at most <paramref name="maximumLength"/> bytes of it.</summary>
    /// <param name="maximumLength">The size the receiver accepts, in bytes.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The value.</returns>
    /// <exception cref="JSTransferException">The value is larger than the receiver accepts, the transfer carries none, or its stream broke.</exception>
    public async ValueTask<JsonElement> ReadJsonAsync(long maximumLength, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumLength);

        if (Stream is null)
        {
            if (Value.ValueKind is JsonValueKind.Undefined)
            {
                throw JSTransferException.Malformed();
            }

            var length = Encoding.UTF8.GetByteCount(Value.GetRawText());

            return length <= maximumLength ? Value : throw JSTransferException.Refused(length, maximumLength);
        }

        return await ReadStreamAsync<JsonElement>(maximumLength, IsText ? DecodeTextAsJson : Parse, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads the value the transfer carries as a <typeparamref name="TValue"/>, at most <paramref name="maximumLength"/> bytes of its JSON.</summary>
    /// <typeparam name="TValue">The type the receiver reads the value as.</typeparam>
    /// <param name="typeInfo">The JSON contract of <typeparamref name="TValue"/>.</param>
    /// <param name="maximumLength">The size the receiver accepts, in bytes.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The value, which is <see langword="null"/> where the browser sent null.</returns>
    /// <exception cref="JSTransferException">The value is larger than the receiver accepts, isn't a <typeparamref name="TValue"/>, or its stream broke.</exception>
    public async ValueTask<TValue?> ReadJsonAsync<TValue>(JsonTypeInfo<TValue> typeInfo, long maximumLength, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(typeInfo);

        return Deserialize(await ReadJsonAsync(maximumLength, cancellationToken).ConfigureAwait(false), typeInfo);
    }

    /// <summary>Discards the value unread, releasing the stream it travels in.</summary>
    public async ValueTask DiscardAsync()
    {
        if (Stream is { } reference)
        {
            await ReleaseAsync(reference).ConfigureAwait(false);
        }
    }

    // A string escaping half a surrogate pair, which a browser's JSON can carry, reads as no text .NET can hold.
    private static string? GetText(JsonElement value)
    {
        if (value.ValueKind is not JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            throw JSTransferException.Malformed(ex);
        }
    }

    // A contract reading numbers from text, as the web's defaults do, reads "NaN" and "Infinity" as numbers no double can be used as.
    private static JsonTypeInfo<TValue> GetStrictTypeInfo<TValue>(JsonTypeInfo<TValue> typeInfo)
        => typeInfo.Options.NumberHandling is JsonNumberHandling.Strict
            ? typeInfo
            : (JsonTypeInfo<TValue>)StrictOptions.GetValue(typeInfo.Options, static options => new JsonSerializerOptions(options) { NumberHandling = JsonNumberHandling.Strict }).GetTypeInfo(typeof(TValue));

    // A browser's JSON writes no number a double can't hold, so one past it was written by something else.
    private static bool HasOnlyFiniteNumbers(JsonElement value)
        => value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetDouble(out var number) && double.IsFinite(number),
            JsonValueKind.Array => value.EnumerateArray().All(HasOnlyFiniteNumbers),
            JsonValueKind.Object => value.EnumerateObject().All(property => HasOnlyFiniteNumbers(property.Value)),
            _ => true,
        };

    // A stream past the accepted size, or declaring a length no stream has, is refused before a byte of it is read, and one within the
    // size is read whole before it is decoded.
    private async ValueTask<TResult> ReadStreamAsync<TResult>(long maximumLength, Func<byte[], TResult> decode, CancellationToken cancellationToken)
    {
        var reference = Stream!;

        try
        {
            if (reference.Length < 0)
            {
                throw JSTransferException.Malformed();
            }

            maximumLength = Math.Min(maximumLength, Array.MaxLength);

            if (reference.Length > maximumLength)
            {
                throw JSTransferException.Refused(reference.Length, maximumLength);
            }

            await using var stream = await reference.OpenReadStreamAsync(maximumLength, cancellationToken).ConfigureAwait(false);

            return decode(await ReadBytesAsync(stream, reference.Length, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception ex) when (IsBreak(ex))
        {
            throw JSTransferException.Broken(ex);
        }
        finally
        {
            // The read answers as the release starts, since a dropped connection never answers a release.
            _ = ReleaseAsync(reference);
        }
    }

    // A stream's bytes are read a piece at a time, with a yield between pieces: under WebAssembly .NET runs on the page's main thread and
    // each piece answers at once, so megabytes read in one go would hold the page until all of them had arrived. A stream ending short
    // of the length it declared is a break. The bytes' buffer grows as they arrive, so a stream holds what it sent, whatever it declared.
    private static async ValueTask<byte[]> ReadBytesAsync(Stream stream, long length, CancellationToken cancellationToken)
    {
        var bytes = new byte[Math.Min(length, PieceLength)];
        var received = 0;

        while (received < length)
        {
            if (received > 0)
            {
                await Task.Yield();
            }

            if (received == bytes.Length)
            {
                Array.Resize(ref bytes, (int)Math.Min(length, bytes.Length * 2L));
            }

            var read = await stream.ReadAsync(bytes.AsMemory(received, Math.Min(PieceLength, bytes.Length - received)), cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                throw new EndOfStreamException($"The stream ended after {received} of the {length} bytes it declared.");
            }

            received += read;
        }

        return bytes;
    }

    // A text's bytes are its UTF-8, a byte order mark at their start read as one.
    private static string DecodeText(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes, writable: false), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        return reader.ReadToEnd();
    }

    private static JsonElement DecodeTextAsJson(byte[] bytes)
        => JsonSerializer.SerializeToElement(DecodeText(bytes), JSTransferJsonContext.Default.String);

    private static JsonElement Parse(byte[] bytes)
    {
        using var document = JsonDocument.Parse(bytes);

        return document.RootElement.Clone();
    }

    // A release that doesn't reach the browser has nothing left to release there, its runtime having gone or failed the call.
    private static async Task ReleaseAsync(IJSStreamReference reference)
    {
        try
        {
            await reference.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is JSDisconnectedException or JSException or OperationCanceledException or ObjectDisposedException)
        {
            // The read has answered with what it read, and a release the connection or the runtime ended leaves nothing of the read's behind.
        }
    }

    // What a stream answers when it stalls, ends short, carries what doesn't parse or its runtime goes away.
    private static bool IsBreak(Exception exception)
        => exception is IOException or JsonException or InvalidOperationException or TimeoutException or JSException or JSDisconnectedException;
}

/// <summary>The JSON the transfer writes a streamed text into, generated so trimming keeps it.</summary>
[JsonSerializable(typeof(string))]
internal sealed partial class JSTransferJsonContext : JsonSerializerContext;
