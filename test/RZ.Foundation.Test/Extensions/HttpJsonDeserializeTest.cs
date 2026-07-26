using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using JetBrains.Annotations;

namespace RZ.Foundation.Extensions;

/// <summary>
/// Covers <c>DeserializedJson</c>: which serializer options it defaults to, and how it treats a null body.
/// </summary>
[UsedImplicitly(ImplicitUseTargetFlags.Members)]
public sealed class HttpJsonDeserializeTest
{
    enum Status
    {
        [JsonStringEnumMemberName("active")] Active,
        [JsonStringEnumMemberName("closed")] Closed
    }

    sealed record Account(string Name, Status Status);

    const string AccountJson = """{"name":"RZ","status":"active"}""";

    [Test, DisplayName("DeserializedJson defaults to the RZ recommended options, not the Web defaults")]
    public async ValueTask DeserializedJson_defaults_to_rz_options() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, HttpJsonTestStubs.Json(AccountJson));

        var result = await response.DeserializedJson<Account>();

        await Assert.That(Success(result, out var account)).IsTrue().Because("string enums require the RZ converter set");
        await Assert.That(account!.Name).IsEqualTo("RZ");
        await Assert.That(account.Status).IsEqualTo(Status.Active);
    }

    [Test, DisplayName("The same payload fails under the plain Web defaults — proving the default above matters")]
    public async ValueTask Web_defaults_cannot_read_the_same_payload() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, HttpJsonTestStubs.Json(AccountJson));

        var result = await response.DeserializedJson<Account>(new JsonSerializerOptions(JsonSerializerDefaults.Web));

        await Assert.That(result.IsFail).IsTrue().Because("without the RZ converters the string enum cannot be read");
    }

    [Test, DisplayName("An explicitly supplied option set is still honoured")]
    public async ValueTask Explicit_options_are_honoured() {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, HttpJsonTestStubs.Json(AccountJson));

        var result = await response.DeserializedJson<Account>(options);

        await Assert.That(Success(result, out var account)).IsTrue();
        await Assert.That(account!.Status).IsEqualTo(Status.Active);
    }

    [Test, DisplayName("A null JSON body is a failure, not a successful null")]
    public async ValueTask Null_body_is_a_failure() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, HttpJsonTestStubs.Json("null"));

        var result = await response.DeserializedJson<Account>();

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Is(StandardErrorCodes.INVALID_RESPONSE)).IsTrue();
        await Assert.That(result.UnwrapError().Message).IsEqualTo("Response body is null");
    }

    [Test, DisplayName("A malformed body reports a deserialization failure, traced with the target type")]
    public async ValueTask Malformed_body_reports_failure() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.OK, HttpJsonTestStubs.Json("{not json"));

        var result = await response.DeserializedJson<Account>();

        await Assert.That(result.IsFail).IsTrue();

        var error = result.UnwrapError();
        await Assert.That(error.Is(StandardErrorCodes.UNHANDLED)).IsTrue();
        // Trace() records its description as a location comment; it does not alter the message.
        await Assert.That(error.Locations.Any(l => l.Comment == "Deserialize to Account failed")).IsTrue();
    }

    [Test, DisplayName("An unsuccessful status reports the status code without touching the body")]
    public async ValueTask Unsuccessful_status_reports_http_error() {
        var response = HttpJsonTestStubs.Response(HttpStatusCode.NotFound, HttpJsonTestStubs.Json(AccountJson), "Not Found");

        var result = await response.DeserializedJson<Account>();

        await Assert.That(result.IsFail).IsTrue();
        await Assert.That(result.UnwrapError().Is(StandardErrorCodes.HTTP_ERROR)).IsTrue();
        await Assert.That(result.UnwrapError().Data!).Contains("NotFound");
    }
}
