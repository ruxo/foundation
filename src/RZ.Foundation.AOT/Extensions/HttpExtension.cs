using System.Diagnostics.CodeAnalysis;
using System.Net;
using RZ.Foundation.Helpers;

namespace RZ.Foundation.Extensions;

public static class HttpExtension
{
    extension(HttpClient http)
    {
        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Get([StringSyntax("Uri"), UriString("GET")] string? requestUri, CancellationToken cancel = default)
            => Wrap(() => http.GetAsync(requestUri, cancel));

        /// <summary>
        /// Sends a GET request with an explicit <see cref="HttpCompletionOption"/>. Pass
        /// <see cref="HttpCompletionOption.ResponseHeadersRead"/> when you intend to stream the body,
        /// otherwise the whole body is buffered into memory before this method returns.
        /// </summary>
        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Get([StringSyntax("Uri"), UriString("GET")] string? requestUri, HttpCompletionOption completionOption,
                                                           CancellationToken cancel = default)
            => Wrap(() => http.GetAsync(requestUri, completionOption, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Get(Uri? requestUri, CancellationToken cancel = default)
            => Wrap(() => http.GetAsync(requestUri, cancel));

        /// <inheritdoc cref="Get(string,HttpCompletionOption,CancellationToken)"/>
        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Get(Uri? requestUri, HttpCompletionOption completionOption, CancellationToken cancel = default)
            => Wrap(() => http.GetAsync(requestUri, completionOption, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Post([StringSyntax("Uri"), UriString("POST")] string? requestUri, HttpContent? content,
                                                            CancellationToken cancel = default)
            => Wrap(() => http.PostAsync(requestUri, content, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Post(Uri? requestUri, HttpContent? content, CancellationToken cancel = default)
            => Wrap(() => http.PostAsync(requestUri, content, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Put([StringSyntax("Uri"), UriString("PUT")] string? requestUri, HttpContent? content,
                                                           CancellationToken cancel = default)
            => Wrap(() => http.PutAsync(requestUri, content, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Put(Uri? requestUri, HttpContent? content, CancellationToken cancel = default)
            => Wrap(() => http.PutAsync(requestUri, content, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Patch([StringSyntax("Uri"), UriString("PATCH")] string? requestUri, HttpContent? content,
                                                             CancellationToken cancel = default)
            => Wrap(() => http.PatchAsync(requestUri, content, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Patch(Uri? requestUri, HttpContent? content, CancellationToken cancel = default)
            => Wrap(() => http.PatchAsync(requestUri, content, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Delete([StringSyntax("Uri"), UriString("DELETE")] string? requestUri, CancellationToken cancel = default)
            => Wrap(() => http.DeleteAsync(requestUri, cancel));

        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> Delete(Uri? requestUri, CancellationToken cancel = default)
            => Wrap(() => http.DeleteAsync(requestUri, cancel));

        /// <summary>
        /// Sends the request and captures any exception as a failed <see cref="Outcome{T}"/>.
        /// Named <c>TrySend</c> rather than <c>Send</c> because an extension member named <c>Send</c> would be
        /// shadowed by the <see cref="HttpClient.Send(HttpRequestMessage)"/> instance method and could never be invoked.
        /// </summary>
        [PublicAPI]
        public ValueTask<Outcome<HttpResponseMessage>> TrySend(HttpRequestMessage request, CancellationToken cancel = default)
            => Wrap(() => http.SendAsync(request, cancel));
    }

    extension(HttpContent content)
    {
        [PublicAPI]
        public async ValueTask<Outcome<byte[]>> ReadAsByteArray() {
            try{
                return await content.ReadAsByteArrayAsync().ConfigureAwait(false);
            }
            catch (Exception e){
                return ErrorFrom.Exception(e);
            }
        }

        [PublicAPI]
        public async ValueTask<Outcome<Stream>> ReadStream() {
            try{
                return await content.ReadAsStreamAsync().ConfigureAwait(false);
            }
            catch (Exception e){
                return ErrorFrom.Exception(e);
            }
        }

        [PublicAPI]
        public async ValueTask<Outcome<string>> ReadAsString() {
            try{
                return await content.ReadAsStringAsync().ConfigureAwait(false);
            }
            catch (Exception e){
                return ErrorFrom.Exception(e);
            }
        }
    }

    extension(HttpResponseMessage r)
    {
        async ValueTask<Outcome<T>> Read<T>(Func<HttpContent, ValueTask<Outcome<T>>> reader, string readError)
            => r.IsSuccessStatusCode
                   ? Success(await reader(r.Content).ConfigureAwait(false), out var v, out var e) ? v : e.Trace(readError)
                   : HttpError(r.StatusCode, r.ReasonPhrase);

        /// <summary>
        /// Read string from response and close response.
        /// </summary>
        /// <returns></returns>
        [PublicAPI]
        public async ValueTask<Outcome<string>> ReadString() {
            using(r) return await r.Read(c => c.ReadAsString(), "Read string failed").ConfigureAwait(false);
        }

        /// <summary>
        /// Read byte array from response and close response.
        /// </summary>
        /// <returns></returns>
        [PublicAPI]
        public async ValueTask<Outcome<byte[]>> ReadByteArray() {
            using(r) return await r.Read(c => c.ReadAsByteArray(), "Read byte array failed").ConfigureAwait(false);
        }

        /// <summary>
        /// Read stream from response. The response is disposed when the returned stream is disposed, or immediately if the read fails.
        /// </summary>
        [PublicAPI]
        public async ValueTask<Outcome<Stream>> ReadStream() {
            if (Fail(await r.Read(c => c.ReadStream(), "Read stream failed").ConfigureAwait(false), out var e, out var stream)) {
                r.Dispose();
                return e;
            }
            return OwnedStream.Of(stream, r); // OwnedStream now owns the response's lifetime
        }
    }

    extension(ValueTask<Outcome<HttpResponseMessage>> task)
    {
        async ValueTask<Outcome<T>> Read<T>(Func<HttpResponseMessage, ValueTask<Outcome<T>>> reader) {
            try{
                if (Fail(await task.ConfigureAwait(false), out var e, out var r)) return e.Trace("Read response failed");
                return await reader(r).ConfigureAwait(false);
            }
            catch (Exception e){
                return ErrorFrom.Exception(e);
            }
        }

        [PublicAPI]
        public ValueTask<Outcome<string>> ReadString() => task.Read(r => r.ReadString());

        [PublicAPI]
        public ValueTask<Outcome<byte[]>> ReadByteArray() => task.Read(r => r.ReadByteArray());

        [PublicAPI]
        public async ValueTask<Outcome<Stream>> ReadStream() {
            try{
                if (Fail(await task.ConfigureAwait(false), out var e, out var r)) return e.Trace("Read response failed");
                return await r.ReadStream().ConfigureAwait(false); // r.ReadStream() owns the response on both success and failure
            }
            catch (Exception ex){
                return ErrorFrom.Exception(ex);
            }
        }
    }

    [PublicAPI]
    public static ValueTask<Outcome<Stream>> ReadStream(this Task<HttpResponseMessage> task)
        => TryCatch(async () => await task.ConfigureAwait(false)).ReadStream();

    /// <summary>
    /// Builds the standard failure <see cref="ErrorInfo"/> for an unsuccessful HTTP response.
    /// </summary>
    [PublicAPI]
    public static ErrorInfo HttpError(HttpStatusCode status, string? reasonPhrase, string? body = null)
        => new(HTTP_ERROR, $"({status}) HTTP failed",
               data: ToJson(("StatusCode", status.ToString()),
                            ("ReasonPhrase", reasonPhrase),
                            ("Body", body)));

    static async ValueTask<Outcome<HttpResponseMessage>> Wrap(Func<Task<HttpResponseMessage>> call) {
        try {
            return await call().ConfigureAwait(false);
        }
        catch (Exception e) {
            return ErrorFrom.Exception(e);
        }
    }
}