using System.Net;
using System.Net.Http;
using JetBrains.Annotations;

namespace RZ.Foundation.Extensions;

/// <summary>
/// Covers <c>MustSucceed</c>, including the short-circuit that skips reading a body the server has
/// already declared empty.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.Members)]
public sealed class HttpJsonMustSucceedTest
{
    [Test, DisplayName("A known-empty body is accepted without reading it")]
    public async ValueTask Known_empty_body_is_not_read() {
        var content = new CountingContent();
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, content);

        var result = await response.MustSucceed();

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(content.ReadCount).IsEqualTo(0).Because("Content-Length 0 already proves the body is empty");
    }

    [Test, DisplayName("An unknown-length empty body is read and accepted")]
    public async ValueTask Unknown_length_empty_body_is_read_and_accepted() {
        var content = new CountingContent(lengthIsKnown: false);
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, content);

        var result = await response.MustSucceed();

        await Assert.That(result.IsSuccess).IsTrue();
        await Assert.That(content.ReadCount).IsEqualTo(1).Because("an unknown length must still be verified by reading");
    }

    [Test, DisplayName("An unexpected body on a successful response is a validation failure")]
    public async ValueTask Unexpected_body_fails_validation() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, new StringContent("surprise"));

        var result = await response.MustSucceed();

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Is(StandardErrorCodes.VALIDATION_FAILED)).IsTrue();
        await Assert.That(result.UnwrapError().Data).IsEqualTo("surprise");
    }

    [Test, DisplayName("A failed status reports the status code even when the body is empty")]
    public async ValueTask Failed_status_reports_status_code() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.Forbidden, new CountingContent(), "Forbidden");

        var result = await response.MustSucceed();

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Is(StandardErrorCodes.HTTP_ERROR)).IsTrue();
        await Assert.That(result.UnwrapError().Data!).Contains("Forbidden");
    }
}
