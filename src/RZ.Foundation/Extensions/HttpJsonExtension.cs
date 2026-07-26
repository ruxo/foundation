using System;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using RZ.Foundation.Types;

namespace RZ.Foundation.Extensions;

public static class HttpJsonExtension
{
    extension(HttpClient http)
    {
        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> PostJson<T>([StringSyntax("Uri"), UriString("POST")] string? requestUri, T body,
                                                                   JsonSerializerOptions? options = null, CancellationToken cancel = default)
            => Wrap(() => http.PostAsJsonAsync(requestUri, body, options ?? RzRecommendedJsonOptions, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> PostJson<T>(Uri? requestUri, T body,
                                                                   JsonSerializerOptions? options = null, CancellationToken cancel = default)
            => Wrap(() => http.PostAsJsonAsync(requestUri, body, options ?? RzRecommendedJsonOptions, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> PutJson<T>([StringSyntax("Uri"), UriString("PUT")] string? requestUri, T body,
                                                                  JsonSerializerOptions? options = null, CancellationToken cancel = default)
            => Wrap(() => http.PutAsJsonAsync(requestUri, body, options ?? RzRecommendedJsonOptions, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> PutJson<T>(Uri? requestUri, T body,
                                                                  JsonSerializerOptions? options = null, CancellationToken cancel = default)
            => Wrap(() => http.PutAsJsonAsync(requestUri, body, options ?? RzRecommendedJsonOptions, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> PatchJson<T>([StringSyntax("Uri"), UriString("PATCH")] string? requestUri, T body,
                                                                    JsonSerializerOptions? options = null, CancellationToken cancel = default)
            => Wrap(() => http.PatchAsJsonAsync(requestUri, body, options ?? RzRecommendedJsonOptions, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> PatchJson<T>(Uri? requestUri, T body,
                                                                    JsonSerializerOptions? options = null, CancellationToken cancel = default)
            => Wrap(() => http.PatchAsJsonAsync(requestUri, body, options ?? RzRecommendedJsonOptions, cancel));
    }

    extension(HttpResponseMessage r)
    {
        /// <summary>
        /// Deserializes the response body as JSON. Note that the response will be disposed.
        /// </summary>
        [PublicAPI]
        public async ValueTask<Outcome<T>> DeserializedJson<T>(JsonSerializerOptions? options = null) {
            using (r){
                if (!r.IsSuccessStatusCode)
                    return HttpExtension.HttpError(r.StatusCode, r.ReasonPhrase);

                T? v;
                try{
                    v = await r.Content.ReadFromJsonAsync<T>(options ?? RzRecommendedJsonOptions).ConfigureAwait(false);
                }
                catch (Exception ex){
                    return ErrorFrom.Exception(ex).Trace($"Deserialize to {typeof(T).Name} failed");
                }

                return v is null ? ErrorInfo.New(INVALID_RESPONSE, "Response body is null") : v;
            }
        }

        /// <summary>
        /// Asserts that the response is successful and returns the deserialized body. Note that the response will be disposed.
        /// </summary>
        [PublicAPI]
        public async ValueTask<Outcome<T>> ExpectJson<T>(JsonSerializerOptions? options = null) {
            ErrorInfo? e;
            if (r.IsSuccessStatusCode)
                // DeserializedJson disposes the response.
                return Success(await r.DeserializedJson<T>(options).ConfigureAwait(false), out var v, out e)
                           ? v
                           : e.Wrap(INVALID_RESPONSE, "Invalid response");

            using (r)
                return Fail(await r.Content.ReadAsString().ConfigureAwait(false), out e, out var body)
                           ? e.Trace("Read response failed")
                           : ExtractError<T>(r.StatusCode, r.ReasonPhrase, body, options);
        }

        /// <summary>
        /// Asserts that the response is successful and does not contain a body. Note that the response will be disposed.
        /// </summary>
        [PublicAPI]
        public async ValueTask<Outcome<Unit>> MustSucceed(JsonSerializerOptions? options = null) {
            using var _ = r;

            // A known-empty body needs no read.
            if (r is { IsSuccessStatusCode: true, Content.Headers.ContentLength: 0 }) return unit;

            if (Fail(await r.Content.ReadAsString().ConfigureAwait(false), out var e, out var body)) return e.Trace("From HTTP response");

            if (r.IsSuccessStatusCode){
                if (body.Length > 0)
                    return new ErrorInfo(VALIDATION_FAILED, "Does not expect any response body.", data: body);
                return unit;
            }
            return ExtractError<Unit>(r.StatusCode, r.ReasonPhrase, body, options);
        }

        [PublicAPI]
        public async ValueTask<Outcome<Unit>> CheckSucceed(JsonSerializerOptions? options = null) {
            using (r)
                return r.IsSuccessStatusCode
                           ? unit
                           : ExtractError<Unit>(r.StatusCode,
                                                r.ReasonPhrase,
                                                Success(await r.Content.ReadAsString().ConfigureAwait(false), out var body)
                                                    ? body
                                                    : string.Empty,
                                                options);
        }
    }

    extension(ValueTask<Outcome<HttpResponseMessage>> task)
    {
        [PublicAPI]
        public ValueTask<Outcome<Unit>> MustSucceed(JsonSerializerOptions? options = null)
            => from r in task
               from _ in r.MustSucceed(options)
               select unit;

        [PublicAPI]
        public ValueTask<Outcome<Unit>> CheckSucceed(JsonSerializerOptions? options = null)
            => from r in task
               from _ in r.CheckSucceed(options)
               select unit;

        [PublicAPI]
        public async ValueTask<Outcome<T>> DeserializedJson<T>(JsonSerializerOptions? options = null) {
            if (Fail(await task.ConfigureAwait(false), out var e, out var r))
                return e.Trace("Read response failed");
            return await r.DeserializedJson<T>(options).ConfigureAwait(false); // disposes the response
        }
    }

    /// <summary>
    /// Interprets an error response body as an <see cref="ErrorInfo"/>, falling back to a
    /// standard HTTP failure that preserves the status code.
    /// </summary>
    [PublicAPI]
    public static Outcome<T> ExtractError<T>(HttpStatusCode status, string? reasonPhrase, string body, JsonSerializerOptions? options) {
        if (Success(JsonDeserialize<ErrorInfo>(body, options), out var errorInfo) && !string.IsNullOrEmpty(errorInfo.Code))
            return errorInfo.Trace("From HTTP response");
        return HttpExtension.HttpError(status, reasonPhrase, body);
    }

    /// <summary>
    /// Status-less overload kept for backward compatibility. Prefer the overload taking
    /// <see cref="HttpStatusCode"/>.
    /// </summary>
    [PublicAPI]
    public static Outcome<T> ExtractError<T>(string body, JsonSerializerOptions? options)
        => Success(JsonDeserialize<ErrorInfo>(body, options), out var errorInfo) && !string.IsNullOrEmpty(errorInfo.Code)
               ? errorInfo.Trace("From HTTP response")
               : ErrorInfo.New(HTTP_ERROR, data: body);

    [PublicAPI]
    public static ValueTask<Outcome<T>> DeserializedJson<T>(this Task<HttpResponseMessage> task, JsonSerializerOptions? options = null)
        => TryCatch(async () => await task.ConfigureAwait(false)).DeserializedJson<T>(options);

    static async ValueTask<Outcome<HttpResponseMessage>> Wrap(Func<Task<HttpResponseMessage>> call) {
        try{
            return await call().ConfigureAwait(false);
        }
        catch (Exception e){
            return ErrorFrom.Exception(e);
        }
    }
}