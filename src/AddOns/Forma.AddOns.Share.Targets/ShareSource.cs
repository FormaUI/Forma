namespace Forma.Framework.Share.Targets;

/// <summary>Reads the resource a target uploads itself, no further than the length its service takes.</summary>
internal static class ShareSource
{
    private const int ChunkSize = 81920;

    /// <summary>The resource's content, read from its address as far as <paramref name="maximumLength"/> bytes.</summary>
    /// <remarks>
    /// The connection's <see cref="HttpClient.Timeout"/> bounds the whole read, the body's as well as the wait for its headers,
    /// so a source that stalls or trickles once its headers arrive fails the share.
    /// </remarks>
    /// <param name="http">The connection to read over.</param>
    /// <param name="source">The resource's address.</param>
    /// <param name="maximumLength">The longest content the target's service takes.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <exception cref="HttpRequestException">The address answered with a failure, or with content longer than <paramref name="maximumLength"/>.</exception>
    /// <exception cref="TimeoutException">The read took longer than the connection's timeout.</exception>
    public static async Task<byte[]> ReadAsync(HttpClient http, Uri source, long maximumLength, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(http.Timeout);

        try
        {
            return await ReadWithinAsync(http, source, maximumLength, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The resource took longer than the connection's timeout of {http.Timeout} to read.", exception);
        }
    }

    private static async Task<byte[]> ReadWithinAsync(HttpClient http, Uri source, long maximumLength, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(source, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        // A declared length past the limit is refused before a byte is read; an undeclared or understated one, as it is read.
        if (response.Content.Headers.ContentLength > maximumLength)
        {
            throw CreateTooLong(maximumLength);
        }

        var content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (content.ConfigureAwait(false))
        {
            using var buffer = new MemoryStream();
            var chunk = new byte[ChunkSize];
            int read;

            while ((read = await content.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
            {
                if (buffer.Length + read > maximumLength)
                {
                    throw CreateTooLong(maximumLength);
                }

                await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            }

            return buffer.ToArray();
        }
    }

    private static HttpRequestException CreateTooLong(long maximumLength)
        => new($"The resource is longer than the {maximumLength} bytes the service takes in one upload.");
}
