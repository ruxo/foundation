using System.Net;

namespace RZ.Foundation.Extensions;

/// <summary>
/// Returns a canned response and records the request it was given.
/// </summary>
sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    public StubHandler(HttpStatusCode status, HttpContent? content = null)
        : this(_ => new HttpResponseMessage(status) { Content = content ?? new StringContent(string.Empty) }) { }

    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
        LastRequest = request;
        return Task.FromResult(responder(request));
    }
}

/// <summary>
/// Always fails the send with the given exception.
/// </summary>
sealed class ThrowingHandler(Func<Exception> exceptionFactory) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromException<HttpResponseMessage>(exceptionFactory());
}

/// <summary>
/// String content that records whether it has been disposed. Disposing an <see cref="HttpResponseMessage"/>
/// disposes its content, so this is the observable proxy for "the response was disposed".
/// </summary>
sealed class TrackingContent(string payload) : StringContent(payload)
{
    public bool Disposed { get; private set; }

    protected override void Dispose(bool disposing) {
        if (disposing) Disposed = true;
        base.Dispose(disposing);
    }
}

/// <summary>
/// Content that fails while its stream is being opened, and records whether it has been disposed.
/// </summary>
sealed class FailingContent : HttpContent
{
    public bool Disposed { get; private set; }

    protected override Task<Stream> CreateContentReadStreamAsync() => throw new IOException("stream unavailable");

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => throw new IOException("stream unavailable");

    protected override bool TryComputeLength(out long length) {
        length = 0;
        return false;
    }

    protected override void Dispose(bool disposing) {
        if (disposing) Disposed = true;
        base.Dispose(disposing);
    }
}
