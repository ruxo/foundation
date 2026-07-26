using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RZ.Foundation.Extensions;

static class HttpJsonTestStubs
{
    public static HttpContent Json(string body) => new StringContent(body, Encoding.UTF8, "application/json");

    public static HttpResponseMessage Response(HttpStatusCode status, HttpContent? content = null, string? reasonPhrase = null) {
        var r = new HttpResponseMessage(status) { Content = content ?? new StringContent(string.Empty) };
        if (reasonPhrase is not null) r.ReasonPhrase = reasonPhrase;
        return r;
    }
}

/// <summary>
/// Returns a canned response, recording the request and its (buffered) body.
/// </summary>
sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
{
    public RecordingHandler(HttpStatusCode status, HttpContent? content = null)
        : this(_ => HttpJsonTestStubs.Response(status, content)) { }

    public HttpRequestMessage? LastRequest { get; private set; }
    public string? LastRequestBody { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
        LastRequest = request;
        // Buffer the body now — HttpClient disposes the request content once the call completes.
        if (request.Content is not null)
            LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
        return responder(request);
    }
}

/// <summary>
/// Content that records how many times its body was actually read, and reports whatever
/// <c>Content-Length</c> the test asks for.
/// </summary>
sealed class CountingContent : HttpContent
{
    readonly byte[] payload;
    readonly bool lengthIsKnown;

    /// <param name="body">The body to serve.</param>
    /// <param name="lengthIsKnown">
    /// When false, <c>Content-Length</c> stays null (the "unknown length" case a server may produce
    /// with chunked transfer encoding).
    /// </param>
    public CountingContent(string body = "", bool lengthIsKnown = true) {
        payload = Encoding.UTF8.GetBytes(body);
        this.lengthIsKnown = lengthIsKnown;
    }

    public int ReadCount { get; private set; }

    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) {
        ReadCount++;
        return stream.WriteAsync(payload, 0, payload.Length);
    }

    protected override bool TryComputeLength(out long length) {
        length = payload.Length;
        return lengthIsKnown;
    }
}
