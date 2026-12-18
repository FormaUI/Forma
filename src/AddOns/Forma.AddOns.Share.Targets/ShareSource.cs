namespace Forma.Framework.Share.Targets;

using System.Net;

/// <summary>Uploads the resource a target fetches itself, no further than the length its service takes.</summary>
internal static class ShareSource
{
    private const int ChunkSize = 81920;

    /// <summary>Uploads the resource's content from its address, as far as <paramref name="maximumLength"/> bytes, through the request <paramref name="createUpload"/> makes around it.</summary>
    /// <remarks>
    /// A resource that declares its length streams into the upload as it is read, and one that doesn't is read into memory first, once, so the
    /// upload declares its length either way. The connection's <see cref="HttpClient.Timeout"/> bounds the whole share, the resource's body as
    /// well as the wait for its headers, so a source that stalls or trickles once its headers arrive fails the share.
    /// </remarks>
    /// <param name="http">The connection to read and upload over.</param>
    /// <param name="source">The resource's address.</param>
    /// <param name="maximumLength">The longest content the target's service takes.</param>
    /// <param name="createUpload">Makes the upload request carrying the resource's content.</param>
    /// <param name="cancellationToken">Cancels the share.</param>
    /// <exception cref="HttpRequestException">The address or the service answered with a failure, or the content is longer than <paramref name="maximumLength"/>.</exception>
    /// <exception cref="TimeoutException">The share took longer than the connection's timeout.</exception>
    public static async Task UploadAsync(HttpClient http, Uri source, long maximumLength, Func<HttpContent, HttpRequestMessage> createUpload, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(http.Timeout);

        try
        {
            await UploadWithinAsync(http, source, maximumLength, createUpload, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The resource took longer than the connection's timeout of {http.Timeout} to share.", exception);
        }
    }

    private static async Task UploadWithinAsync(HttpClient http, Uri source, long maximumLength, Func<HttpContent, HttpRequestMessage> createUpload, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        // A declared length past the limit is refused before a byte is read; an undeclared or understated one, as it is read.
        var declaredLength = response.Content.Headers.ContentLength;

        if (declaredLength > maximumLength)
        {
            throw CreateTooLong(maximumLength);
        }

        var body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (body.ConfigureAwait(false))
        {
            using var content = declaredLength is { } length
                ? new SourceContent(length, (destination, token) => CopyAsync(body, destination, maximumLength, token))
                : await ReadChunksAsync(body, maximumLength, cancellationToken).ConfigureAwait(false);
            using var request = createUpload(content);
            using var upload = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            upload.EnsureSuccessStatusCode();
        }
    }

    // Copies the content as it is read, failing once it runs past the limit.
    private static async Task CopyAsync(Stream content, Stream destination, long maximumLength, CancellationToken cancellationToken)
    {
        var chunk = new byte[ChunkSize];
        long copied = 0;
        int read;

        while ((read = await content.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            copied += read;

            if (copied > maximumLength)
            {
                throw CreateTooLong(maximumLength);
            }

            await destination.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }
    }

    // Reads the whole content into full chunks, each its own, so memory holds it once however long it turns out, failing once it runs past the limit.
    private static async Task<SourceContent> ReadChunksAsync(Stream content, long maximumLength, CancellationToken cancellationToken)
    {
        var chunks = new List<ReadOnlyMemory<byte>>();
        long length = 0;
        int filled;

        do
        {
            var chunk = new byte[ChunkSize];
            filled = await content.ReadAtLeastAsync(chunk, ChunkSize, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
            length += filled;

            if (length > maximumLength)
            {
                throw CreateTooLong(maximumLength);
            }

            chunks.Add(chunk.AsMemory(0, filled));
        }
        while (filled == ChunkSize);

        return new SourceContent(length, async (destination, token) =>
        {
            foreach (var chunk in chunks)
            {
                await destination.WriteAsync(chunk, token).ConfigureAwait(false);
            }
        });
    }

    private static HttpRequestException CreateTooLong(long maximumLength)
        => new($"The resource is longer than the {maximumLength} bytes the service takes in one upload.");

    // The resource's content as an upload's body of a known length, written as the upload is sent.
    private sealed class SourceContent(long length, Func<Stream, CancellationToken, Task> writeAsync) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => writeAsync(stream, CancellationToken.None);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
            => writeAsync(stream, cancellationToken);

        protected override bool TryComputeLength(out long computedLength)
        {
            computedLength = length;

            return true;
        }
    }
}
