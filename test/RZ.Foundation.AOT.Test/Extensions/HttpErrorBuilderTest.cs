using System.Net;
using JetBrains.Annotations;

namespace RZ.Foundation.Extensions;

/// <summary>
/// Covers the shared HTTP failure builder used by both the AOT and the JSON extension modules.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.Members)]
public sealed class HttpErrorBuilderTest
{
    [Test, DisplayName("HttpError carries the status code, reason phrase and body")]
    public async ValueTask HttpError_carries_status_reason_and_body() {
        var error = HttpExtension.HttpError(HttpStatusCode.BadGateway, "Bad Gateway", "upstream died");

        await Assert.That(error.Is(StandardErrorCodes.HTTP_ERROR)).IsTrue();
        await Assert.That(error.Message).Contains("BadGateway");
        await Assert.That(error.Data).IsNotNull();
        await Assert.That(error.Data!).Contains("BadGateway");
        await Assert.That(error.Data!).Contains("Bad Gateway");
        await Assert.That(error.Data!).Contains("upstream died");
    }

    [Test, DisplayName("HttpError omitting the body still reports the status")]
    public async ValueTask HttpError_without_body_reports_status() {
        var error = HttpExtension.HttpError(HttpStatusCode.NotFound, "Not Found");

        await Assert.That(error.Is(StandardErrorCodes.HTTP_ERROR)).IsTrue();
        await Assert.That(error.Message).Contains("NotFound");
        await Assert.That(error.Data!).Contains("NotFound");
    }

    [Test, DisplayName("A failed response read reports the status code")]
    public async ValueTask Failed_read_reports_status_code() {
        var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) {
            Content = new StringContent("down"),
            ReasonPhrase = "Service Unavailable"
        };

        var result = await response.ReadString();

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Data!).Contains("ServiceUnavailable");
    }
}
