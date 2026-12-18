namespace Forma.AddOns.Share.Targets.Tests;

using System.Net;

/// <summary>A message handler that answers a fixed status and records the last request and its body.</summary>
public sealed class RecordingHandler(HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
{
    /// <summary>The request last sent through the handler.</summary>
    public HttpRequestMessage? Request { get; private set; }

    /// <summary>The last request's body as text.</summary>
    public string? Body { get; private set; }

    /// <summary>The content answered to a GET of each absolute address.</summary>
    public Dictionary<string, byte[]> Downloads { get; } = [];

    /// <summary>The length of the zeros answered to a GET of each absolute address, made as they are read.</summary>
    public Dictionary<string, long> GeneratedDownloads { get; } = [];

    /// <summary>The absolute addresses whose GET answers its headers and then sends nothing more until it is canceled.</summary>
    public HashSet<string> StalledDownloads { get; } = [];

    /// <summary>Whether a generated download's answer declares its length.</summary>
    public bool DeclaresLength { get; set; } = true;

    /// <summary>How many bytes of the generated downloads were read.</summary>
    public long GeneratedBytesRead { get; private set; }

    /// <summary>How many bytes of the generated downloads were read when the last request arrived, before its body was read.</summary>
    public long GeneratedBytesReadBeforeRequest { get; private set; }

    /// <summary>The length the last request's body declared.</summary>
    public long? RequestContentLength { get; private set; }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Method == HttpMethod.Get && Downloads.TryGetValue(request.RequestUri!.ToString(), out var bytes))
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        }

        if (request.Method == HttpMethod.Get && GeneratedDownloads.TryGetValue(request.RequestUri!.ToString(), out var length))
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new GeneratedContent(this, length) };
        }

        if (request.Method == HttpMethod.Get && StalledDownloads.Contains(request.RequestUri!.ToString()))
        {
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new StalledStream()) };
        }

        Request = request;
        GeneratedBytesReadBeforeRequest = GeneratedBytesRead;
        RequestContentLength = request.Content?.Headers.ContentLength;
        Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        return new HttpResponseMessage(status);
    }

    // Zeros made as they are read, so a long answer costs nothing until someone reads it.
    private sealed class GeneratedContent(RecordingHandler handler, long contentLength) : HttpContent
    {
        protected override Task<Stream> CreateContentReadStreamAsync()
            => Task.FromResult<Stream>(new ZeroStream(handler, contentLength));

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            using var zeros = new ZeroStream(handler, contentLength);
            await zeros.CopyToAsync(stream).ConfigureAwait(false);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = contentLength;

            return handler.DeclaresLength;
        }
    }

    private sealed class ZeroStream(RecordingHandler handler, long length) : Stream
    {
        private long _position;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = (int)Math.Min(count, length - _position);
            Array.Clear(buffer, offset, read);
            _position += read;
            handler.GeneratedBytesRead += read;

            return read;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
            => throw new NotSupportedException();

        public override void SetLength(long value)
            => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();
    }

    // A body that never arrives: each read waits until it is canceled.
    private sealed class StalledStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await new TaskCompletionSource().Task.WaitAsync(cancellationToken).ConfigureAwait(false);

            return 0;
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override int Read(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
            => throw new NotSupportedException();

        public override void SetLength(long value)
            => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
            => throw new NotSupportedException();
    }
}
