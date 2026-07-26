using System.Net;
using JetBrains.Annotations;

namespace RZ.Foundation.Extensions;

/// <summary>
/// Covers the response-ownership contract of <c>ReadStream</c>: on success the response's lifetime is
/// handed to the returned <c>OwnedStream</c>; on failure the response must be disposed immediately.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.Members)]
public sealed class HttpReadStreamTest
{
    [Test, DisplayName("ReadStream disposes the response when the status is not successful")]
    public async ValueTask ReadStream_disposes_response_on_http_failure() {
        var content = new TrackingContent("not found");
        var response = new HttpResponseMessage(HttpStatusCode.NotFound) { Content = content };

        var result = await response.ReadStream();

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Is(StandardErrorCodes.HTTP_ERROR)).IsTrue();
        await Assert.That(content.Disposed).IsTrue().Because("a failed stream read must not leak the response");
    }

    [Test, DisplayName("ReadStream transfers response ownership to the returned stream on success")]
    public async ValueTask ReadStream_transfers_ownership_on_success() {
        var content = new TrackingContent("payload");
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };

        var result = await response.ReadStream();

        await Assert.That(Success(result, out var stream)).IsTrue();
        await Assert.That(content.Disposed).IsFalse().Because("the response must stay alive while the stream is readable");

        using (var reader = new StreamReader(stream!))
            await Assert.That(await reader.ReadToEndAsync()).IsEqualTo("payload");

        // Disposing the StreamReader disposes the OwnedStream, which in turn disposes the response.
        await Assert.That(content.Disposed).IsTrue();
    }

    [Test, DisplayName("ReadStream over a task chain disposes the response on HTTP failure")]
    public async ValueTask Task_chain_ReadStream_disposes_response_on_http_failure() {
        var content = new TrackingContent("not found");
        using var http = new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = content }));

        var result = await http.Get("https://example.com/missing").ReadStream();

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(content.Disposed).IsTrue();
    }

    [Test, DisplayName("ReadStream disposes the response when opening the content stream throws")]
    public async ValueTask ReadStream_disposes_response_when_content_throws() {
        var content = new FailingContent();
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };

        var result = await response.ReadStream();

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(content.Disposed).IsTrue().Because("a throwing content read must not leak the response either");
    }

    [Test, DisplayName("ReadString closes the response")]
    public async ValueTask ReadString_disposes_response() {
        var content = new TrackingContent("hello");
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = content };

        var result = await response.ReadString();

        await Assert.That(Success(result, out var text)).IsTrue();
        await Assert.That(text).IsEqualTo("hello");
        await Assert.That(content.Disposed).IsTrue();
    }
}
