using System.Net;
using System.Net.Http;
using JetBrains.Annotations;
using RZ.Foundation.Types;

namespace RZ.Foundation.Extensions;

/// <summary>
/// Covers <c>ExtractError</c> and the error-reporting paths of <c>ExpectJson</c>/<c>CheckSucceed</c>,
/// which must preserve the HTTP status code.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.Members)]
public sealed class HttpJsonErrorTest
{
    sealed record Dummy(string Name);

    [Test, DisplayName("ExtractError keeps the status code when the body is not an ErrorInfo")]
    public async ValueTask ExtractError_keeps_status_for_opaque_body() {
        var result = HttpJsonExtension.ExtractError<Dummy>(HttpStatusCode.InternalServerError, "Internal Server Error",
                                                           "<html>it broke</html>", null);

        await Assert.That(result.IsFail).IsTrue();

        var error = result.UnwrapError();
        await Assert.That(error.Is(StandardErrorCodes.HTTP_ERROR)).IsTrue();
        await Assert.That(error.Data!).Contains("InternalServerError");
        await Assert.That(error.Data!).Contains("it broke");
    }

    [Test, DisplayName("ExtractError prefers a serialized ErrorInfo body over the HTTP status")]
    public async ValueTask ExtractError_prefers_serialized_error_info() {
        var body = JsonSerialize(ErrorInfo.New("domain-code", "domain failure")).Unwrap();

        var result = HttpJsonExtension.ExtractError<Dummy>(HttpStatusCode.BadRequest, "Bad Request", body, null);

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Is("domain-code")).IsTrue();
        await Assert.That(result.UnwrapError().Message).IsEqualTo("domain failure");
    }

    [Test, DisplayName("The status-less ExtractError overload still works")]
    public async ValueTask Legacy_ExtractError_overload_still_works() {
        var result = HttpJsonExtension.ExtractError<Dummy>("<html>it broke</html>", null);

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Is(StandardErrorCodes.HTTP_ERROR)).IsTrue();
        await Assert.That(result.UnwrapError().Data!).Contains("it broke");
    }

    [Test, DisplayName("ExpectJson reports the status code for an opaque error body")]
    public async ValueTask ExpectJson_reports_status_code() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.NotFound, HttpJsonTestStubs.Json("\"missing\""), "Not Found");

        var result = await response.ExpectJson<Dummy>();

        await Assert.That(result.IsFail).IsTrue();

        var error = result.UnwrapError();
        await Assert.That(error.Is(StandardErrorCodes.HTTP_ERROR)).IsTrue();
        await Assert.That(error.Data!).Contains("NotFound");
    }

    [Test, DisplayName("ExpectJson returns the body on success")]
    public async ValueTask ExpectJson_returns_body_on_success() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, HttpJsonTestStubs.Json("""{"name":"RZ"}"""));

        var result = await response.ExpectJson<Dummy>();

        await Assert.That(Success(result, out var dummy)).IsTrue();
        await Assert.That(dummy!.Name).IsEqualTo("RZ");
    }

    [Test, DisplayName("CheckSucceed reports the status code for a failed response")]
    public async ValueTask CheckSucceed_reports_status_code() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.ServiceUnavailable, new StringContent("down"), "Service Unavailable");

        var result = await response.CheckSucceed();

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Data!).Contains("ServiceUnavailable");
    }

    [Test, DisplayName("CheckSucceed accepts any successful response regardless of body")]
    public async ValueTask CheckSucceed_accepts_success_with_body() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, new StringContent("anything"));

        var result = await response.CheckSucceed();

        await Assert.That(result.IsSuccess).IsTrue();
    }
}
