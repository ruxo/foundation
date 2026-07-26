using System;
using System.Net;
using System.Net.Http;
using JetBrains.Annotations;

namespace RZ.Foundation.Extensions;

/// <summary>
/// Covers the <see cref="Uri"/> overloads of the JSON verbs.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.Members)]
public sealed class HttpJsonUriOverloadTest
{
    static readonly Uri Target = new("https://example.com/accounts");

    sealed record Payload(string SomeName);

    [Test, DisplayName("PostJson(Uri) forwards the URI and serializes with the RZ options")]
    public async ValueTask PostJson_uri_overload() {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.PostJson(Target, new Payload("hello"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
        await Assert.That(handler.LastRequest!.Method).IsEqualTo(HttpMethod.Post);
        await Assert.That(handler.LastRequestBody).IsEqualTo("""{"someName":"hello"}""");
    }

    [Test, DisplayName("PutJson(Uri) forwards the URI")]
    public async ValueTask PutJson_uri_overload() {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.PutJson(Target, new Payload("hello"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
        await Assert.That(handler.LastRequest!.Method).IsEqualTo(HttpMethod.Put);
        await Assert.That(handler.LastRequestBody).IsEqualTo("""{"someName":"hello"}""");
    }

    [Test, DisplayName("PatchJson(Uri) forwards the URI")]
    public async ValueTask PatchJson_uri_overload() {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.PatchJson(Target, new Payload("hello"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
        await Assert.That(handler.LastRequest!.Method).IsEqualTo(HttpMethod.Patch);
        await Assert.That(handler.LastRequestBody).IsEqualTo("""{"someName":"hello"}""");
    }

    [Test, DisplayName("The string overloads still target the same URI")]
    public async ValueTask String_overloads_target_same_uri() {
        var handler = new RecordingHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.PostJson(Target.ToString(), new Payload("hello"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
    }

    [Test, DisplayName("A JSON verb converts a transport exception into a failed Outcome")]
    public async ValueTask Json_verb_converts_exception_into_failed_outcome() {
        using var http = new HttpClient(new ThrowingJsonHandler());

        var result = await http.PostJson(Target, new Payload("hello"));

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Is(StandardErrorCodes.UNHANDLED)).IsTrue();
    }

    sealed class ThrowingJsonHandler : HttpMessageHandler
    {
        protected override System.Threading.Tasks.Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
                                                                                      System.Threading.CancellationToken cancellationToken)
            => System.Threading.Tasks.Task.FromException<HttpResponseMessage>(new InvalidOperationException("boom"));
    }
}
