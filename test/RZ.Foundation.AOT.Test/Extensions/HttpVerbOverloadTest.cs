using System.Net;
using JetBrains.Annotations;

namespace RZ.Foundation.Extensions;

/// <summary>
/// Covers the <see cref="Uri"/> overloads of the HTTP verbs and the shared exception-to-Outcome wrapper.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.Members)]
public sealed class HttpVerbOverloadTest
{
    static readonly Uri Target = new("https://example.com/resource?q=1");

    [Test, DisplayName("Get(Uri) forwards the URI")]
    public async ValueTask Get_uri_overload_forwards_uri() {
        var handler = new StubHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.Get(Target);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
        await Assert.That(handler.LastRequest!.Method).IsEqualTo(HttpMethod.Get);
    }

    [Test, DisplayName("Get(Uri, HttpCompletionOption) forwards the URI")]
    public async ValueTask Get_uri_completion_option_overload_forwards_uri() {
        var handler = new StubHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        // The completion option is consumed inside HttpClient and is not observable from a stub handler;
        // this asserts the overload resolves and the request still goes out unchanged.
        var result = await http.Get(Target, HttpCompletionOption.ResponseHeadersRead);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
    }

    [Test, DisplayName("Get(string, HttpCompletionOption) forwards the URI")]
    public async ValueTask Get_string_completion_option_overload_forwards_uri() {
        var handler = new StubHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.Get(Target.ToString(), HttpCompletionOption.ResponseHeadersRead);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
    }

    [Test, DisplayName("Post(Uri) forwards the URI and content")]
    public async ValueTask Post_uri_overload_forwards_uri() {
        var handler = new StubHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.Post(Target, new StringContent("body"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
        await Assert.That(handler.LastRequest!.Method).IsEqualTo(HttpMethod.Post);
    }

    [Test, DisplayName("Put(Uri) forwards the URI and content")]
    public async ValueTask Put_uri_overload_forwards_uri() {
        var handler = new StubHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.Put(Target, new StringContent("body"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
        await Assert.That(handler.LastRequest!.Method).IsEqualTo(HttpMethod.Put);
    }

    [Test, DisplayName("Patch(Uri) forwards the URI and content")]
    public async ValueTask Patch_uri_overload_forwards_uri() {
        var handler = new StubHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.Patch(Target, new StringContent("body"));

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
        await Assert.That(handler.LastRequest!.Method).IsEqualTo(HttpMethod.Patch);
    }

    [Test, DisplayName("Delete(Uri) forwards the URI")]
    public async ValueTask Delete_uri_overload_forwards_uri() {
        var handler = new StubHandler(HttpStatusCode.OK);
        using var http = new HttpClient(handler);

        var result = await http.Delete(Target);

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(handler.LastRequest!.RequestUri).IsEqualTo(Target);
        await Assert.That(handler.LastRequest!.Method).IsEqualTo(HttpMethod.Delete);
    }

    [Test, DisplayName("Every verb converts a transport exception into a failed Outcome")]
    public async ValueTask All_verbs_convert_exception_into_failed_outcome() {
        using var http = new HttpClient(new ThrowingHandler(() => new InvalidOperationException("boom")));

        var calls = new (string Name, Func<ValueTask<Outcome<HttpResponseMessage>>> Call)[] {
            ("Get", () => http.Get(Target)),
            ("Get+option", () => http.Get(Target, HttpCompletionOption.ResponseHeadersRead)),
            ("Post", () => http.Post(Target, new StringContent("x"))),
            ("Put", () => http.Put(Target, new StringContent("x"))),
            ("Patch", () => http.Patch(Target, new StringContent("x"))),
            ("Delete", () => http.Delete(Target)),
            ("TrySend", () => http.TrySend(new HttpRequestMessage(HttpMethod.Get, Target)))
        };

        foreach (var (name, call) in calls){
            var result = await call();

            await Assert.That(result.IsFail).IsTrue().Because($"{name} must not throw");
            await Assert.That(result.UnwrapError().Is(StandardErrorCodes.UNHANDLED)).IsTrue().Because($"{name} reported an unexpected code");
        }
    }
}
