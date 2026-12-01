// -----------------------------------------------------------------------
// <copyright file="NetworkRequest.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SEUtilityTools.API.Helpers;

namespace SEUtilityTools.API.NET
{
    public enum RequestType
    {
        Get,
        Post,
        Put,
        Patch,
        Delete,
        Head,
        Options,
        Custom
    }

    public sealed class NetworkResponse
    {
        public HttpStatusCode? StatusCode { get; init; }

        public string? ReasonPhrase { get; init; }

        public Version? HttpVersion { get; init; }

        public byte[] Body { get; init; } = [];

        public string Text { get; init; } = string.Empty;

        public IReadOnlyDictionary<string, string[]> Headers { get; init; } = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyDictionary<string, string[]> ContentHeaders { get; init; } = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        public TimeSpan Elapsed { get; init; }

        public string? Error { get; init; }

        public Exception? Exception { get; init; }

        public bool IsNetworkError => Exception is not null;

        public bool IsSuccessStatusCode => StatusCode.HasValue && (int)StatusCode.Value >= 200 && (int)StatusCode.Value <= 299;

        /// <summary>
        /// Deserializes the response body using the shared JSON options by default.
        /// </summary>
        public T? Deserialize<T>(JsonSerializerOptions? options = null)
        {
            if (Body.Length == 0)
                return default;

            return JsonSerializer.Deserialize<T>(Body, options ?? NetworkRequest.JsonOptions);
        }

        public string? GetHeader(string name)
        {
            if (ContentHeaders.TryGetValue(name, out string[]? contentValues) && contentValues is { Length: > 0 })
                return string.Join(", ", contentValues);

            if (Headers.TryGetValue(name, out string[]? headerValues) && headerValues is { Length: > 0 })
                return string.Join(", ", headerValues);

            return null;
        }

        public override string ToString()
        {
            if (StatusCode.HasValue)
                return $"HTTP {(int)StatusCode.Value} {ReasonPhrase} ({Body.Length} bytes)";

            return Error ?? "Network request failed";
        }

        internal static NetworkResponse FromHttpResponse(HttpResponseMessage response, byte[] body, TimeSpan elapsed)
        {
            string? charset = response.Content.Headers.ContentType?.CharSet?.Trim('"');
            string text = DecodeBody(body, charset);

            return new NetworkResponse
            {
                StatusCode = response.StatusCode,
                ReasonPhrase = response.ReasonPhrase,
                HttpVersion = response.Version,
                Body = body,
                Text = text,
                Headers = CopyHeaders(response.Headers),
                ContentHeaders = CopyHeaders(response.Content.Headers),
                Elapsed = elapsed,
                Error = response.IsSuccessStatusCode ? null : $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}".Trim()
            };
        }

        internal static NetworkResponse FromException(Exception exception, TimeSpan elapsed, bool canceled)
        {
            return new NetworkResponse
            {
                Elapsed = elapsed,
                Exception = exception,
                Error = canceled ? "The request was canceled or timed out." : exception.Message
            };
        }

        private static string DecodeBody(byte[] body, string? charset)
        {
            if (body.Length == 0)
                return string.Empty;

            Encoding encoding = Encoding.UTF8;
            if (!string.IsNullOrWhiteSpace(charset))
            {
                try
                {
                    encoding = Encoding.GetEncoding(charset);
                }
                catch (ArgumentException)
                {
                    // Use UTF-8 when the server advertises an unsupported charset.
                }
            }

            return encoding.GetString(body);
        }

        private static Dictionary<string, string[]> CopyHeaders(HttpHeaders headers)
        {
            Dictionary<string, string[]> copy = new(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, IEnumerable<string>> header in headers)
                copy[header.Key] = header.Value.ToArray();

            return copy;
        }
    }

    public abstract class NetworkRequest
    {
        private static readonly ConcurrentDictionary<NetworkRequest, Task<NetworkResponse>> ActiveRequestMap = new();

        private static readonly HttpClient SharedHttpClient = CreateHttpClient();

        /// <summary>
        /// Shared JSON settings for request payloads and response deserialization.
        /// </summary>
        public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Requests that have been started and not yet cleaned up.
        /// </summary>
        public static IReadOnlyList<NetworkRequest> ActiveRequests => 
            ActiveRequestMap.Keys.ToArray();

        /// <summary>
        /// Requests whose underlying task has not completed yet.
        /// </summary>
        public static IReadOnlyList<NetworkRequest> RunningRequests =>
            ActiveRequestMap.Keys.Where(request => request.Handle is { IsCompleted: false }).ToArray();

        /// <summary>
        /// Removes completed requests from the active list.
        /// </summary>
        public static void Cleanup()
        {
            foreach (NetworkRequest request in ActiveRequestMap.Keys)
            {
                if (request.Handle is not { IsCompleted: true })
                    continue;

                if (ActiveRequestMap.TryRemove(request, out _))
                    request.Cancellation?.Dispose();
            }
        }

        /// <summary>
        /// Removes this request from the active list.
        /// </summary>
        public void RemoveRequest() => ActiveRequestMap.TryRemove(this, out _);

        /// <summary>
        /// The running task for this request, when one exists.
        /// </summary>
        public Task<NetworkResponse>? Handle { get; private set; }

        /// <summary>
        /// Cancellation source for the current request.
        /// </summary>
        public CancellationTokenSource? Cancellation { get; private set; }

        /// <summary>
        /// Cancels the current request, if it is running.
        /// </summary>
        public void Cancel()
        {
            try
            {
                Cancellation?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The request already completed.
            }
        }

        /// <summary>
        /// Gets the name of the request.
        /// </summary>
        public abstract string Name { get; }

        /// <summary>
        /// Gets the endpoint relative to <see cref="DefaultEndpoint"/>.
        /// </summary>
        public virtual string Endpoint => string.Empty;

        /// <summary>
        /// Gets the custom URL to send the request to.
        /// </summary>
        public virtual string CustomUrl => string.Empty;

        /// <summary>
        /// Gets the type of request to use.
        /// </summary>
        public abstract RequestType Method { get; }

        /// <summary>
        /// Gets the HTTP method used when <see cref="Method"/> is
        /// <see cref="RequestType.Custom"/>.
        /// </summary>
        public virtual string CustomMethod => string.Empty;

        /// <summary>
        /// Gets or sets the JSON payload to send with the request.
        /// </summary>
        public virtual Dictionary<string, object?> Payload { get; set; } = [];

        /// <summary>
        /// Gets or sets the headers to use with the request.
        /// </summary>
        public virtual Dictionary<string, string> Headers { get; set; } = [];

        /// <summary>
        /// Gets or sets a raw request body. Used when <see cref="Payload"/> is empty.
        /// </summary>
        public virtual byte[] RawBody { get; set; } = [];

        /// <summary>
        /// Per-request timeout. Set to zero or a negative value to disable it.
        /// </summary>
        public virtual TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);

        /// <summary>
        /// Base URL used when <see cref="Endpoint"/> is relative.
        /// </summary>
        public virtual string DefaultEndpoint => "https://tmelogs.thaumiel-servers.workers.dev/";

        /// <summary>
        /// Resolves which endpoint to actually hit.
        /// Priority: CustomUrl (when enabled) then DefaultEndpoint + Endpoint.
        /// </summary>
        public string ResolvedEndpoint
        {
            get
            {
                if (UseCustomUrl && !string.IsNullOrWhiteSpace(CustomUrl))
                    return CustomUrl;

                if (string.IsNullOrWhiteSpace(DefaultEndpoint))
                    return Endpoint;

                if (string.IsNullOrWhiteSpace(Endpoint))
                    return DefaultEndpoint;

                return new Uri(new Uri(DefaultEndpoint, UriKind.Absolute), Endpoint).ToString();
            }
        }

        public virtual bool UseCustomUrl { get; }

        /// <summary>
        /// Called after a successful HTTP response.
        /// </summary>
        public virtual void OnRequestCompleted(NetworkResponse response) =>
            LogManager.Debug($"Succeeded Sending request for {Name}.");

        /// <summary>
        /// Called after a failed HTTP response, network error, timeout, or cancellation.
        /// </summary>
        public virtual void OnRequestFailed(NetworkResponse response) =>
            LogManager.Debug($"Failed to send request for {Name}: {response.Error}");

        /// <summary>
        /// Starts the request and invokes <paramref name="onComplete"/> when it finishes. 
        /// Prefer <see cref="SendRequestAsync"/> when the caller can await.
        /// </summary>
        public void SendRequest(Action<NetworkResponse>? onComplete = null, CancellationToken cancellationToken = default) =>
            _ = SendRequestAsync(onComplete, cancellationToken);

        /// <summary>
        /// The response is returned even for HTTP errors.
        /// Inspect <see cref="NetworkResponse.IsSuccessStatusCode"/>.
        /// </summary>
        public Task<NetworkResponse> SendAsync(CancellationToken cancellationToken = default) =>
            SendRequestAsync(null, cancellationToken);

        /// <summary>
        /// Starts the request and returns a response for both success and failure.
        /// </summary>
        public virtual Task<NetworkResponse> SendRequestAsync(Action<NetworkResponse>? onComplete = null, CancellationToken cancellationToken = default)
        {
            if (Handle is { IsCompleted: false })
                throw new InvalidOperationException($"Network request '{Name}' is already running.");

            Cancellation?.Dispose();
            Cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            if (Timeout > TimeSpan.Zero)
                Cancellation.CancelAfter(Timeout);

            Task<NetworkResponse> requestTask = SendRequestCoreAsync(onComplete, Cancellation.Token);
            Handle = requestTask;
            ActiveRequestMap[this] = requestTask;

            return AwaitAndCleanupAsync(requestTask);
        }

        private async Task<NetworkResponse> AwaitAndCleanupAsync(Task<NetworkResponse> requestTask)
        {
            try
            {
                return await requestTask.ConfigureAwait(false);
            }
            finally
            {
                if (ActiveRequestMap.TryGetValue(this, out Task<NetworkResponse>? current) && ReferenceEquals(current, requestTask))
                    ActiveRequestMap.TryRemove(this, out _);
            }
        }

        private async Task<NetworkResponse> SendRequestCoreAsync(Action<NetworkResponse>? onComplete, CancellationToken cancellationToken)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            NetworkResponse result;

            try
            {
                using HttpRequestMessage request = CreateRequestMessage();
                using HttpResponseMessage response = await SharedHttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                byte[] body = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                stopwatch.Stop();
                result = NetworkResponse.FromHttpResponse(response, body, stopwatch.Elapsed);

                if (result.IsSuccessStatusCode)
                {
                    InvokeHook(OnRequestCompleted, result, "completion");
                }
                else
                    InvokeHook(OnRequestFailed, result, "failure");
            }
            catch (OperationCanceledException ex)
            {
                stopwatch.Stop();
                result = NetworkResponse.FromException(ex, stopwatch.Elapsed, canceled: cancellationToken.IsCancellationRequested);

                if (cancellationToken.IsCancellationRequested)
                {
                    LogManager.Debug($"Network request '{Name}' was canceled.");
                }
                else
                    LogManager.ErrorNoUpload($"Network request '{Name}' timed out.");

                InvokeHook(OnRequestFailed, result, "failure");
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                result = NetworkResponse.FromException(ex, stopwatch.Elapsed, canceled: false);
                LogManager.ErrorNoUpload($"Network request '{Name}' failed: {ex.Message}");
                InvokeHook(OnRequestFailed, result, "failure");
            }

            if (onComplete is not null)
                InvokeCallback(onComplete, result);

            return result;
        }

        private HttpRequestMessage CreateRequestMessage()
        {
            HttpMethod method = ResolveHttpMethod();
            HttpRequestMessage request = new(method, ResolvedEndpoint);

            bool allowsBody = Method is RequestType.Post or RequestType.Put or RequestType.Patch or RequestType.Delete;
            HttpContent? content = null;

            if (allowsBody && Payload.Count > 0)
            {
                byte[] json = JsonSerializer.SerializeToUtf8Bytes(Payload, JsonOptions);
                content = new ByteArrayContent(json);
                content.Headers.ContentType = new MediaTypeHeaderValue("application/json")
                {
                    CharSet = "utf-8"
                };
            }
            else if (allowsBody && RawBody.Length > 0)
            {
                content = new ByteArrayContent(RawBody);
            }

            request.Content = content;

            if (!Headers.Keys.Any(key => key.Equals("Accept", StringComparison.OrdinalIgnoreCase)))
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            foreach (KeyValuePair<string, string> header in Headers)
            {
                if (header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase) && request.Content is not null)
                {
                    request.Content.Headers.Remove("Content-Type");
                    request.Content.Headers.TryAddWithoutValidation("Content-Type", header.Value);
                    continue;
                }

                if (header.Key.Equals("User-Agent", StringComparison.OrdinalIgnoreCase))
                {
                    request.Headers.UserAgent.Clear();
                    request.Headers.TryAddWithoutValidation("User-Agent", header.Value);
                    continue;
                }

                if (!request.Headers.TryAddWithoutValidation(header.Key, header.Value))
                    request.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            return request;
        }

        private HttpMethod ResolveHttpMethod()
        {
            return Method switch
            {
                RequestType.Get => HttpMethod.Get,
                RequestType.Post => HttpMethod.Post,
                RequestType.Put => HttpMethod.Put,
                RequestType.Patch => HttpMethod.Patch,
                RequestType.Delete => HttpMethod.Delete,
                RequestType.Head => HttpMethod.Head,
                RequestType.Options => HttpMethod.Options,
                RequestType.Custom when !string.IsNullOrWhiteSpace(CustomMethod) => new HttpMethod(CustomMethod),
                _ => throw new InvalidOperationException($"Request '{Name}' has an invalid HTTP method.")
            };
        }

        private void InvokeHook(Action<NetworkResponse> hook, NetworkResponse response, string phase)
        {
            try
            {
                hook(response);
            }
            catch (Exception ex)
            {
                LogManager.ErrorNoUpload($"Network request '{Name}' {phase} handler failed: {ex.Message}");
            }
        }

        private void InvokeCallback(Action<NetworkResponse> callback, NetworkResponse response)
        {
            try
            {
                callback(response);
            }
            catch (Exception ex)
            {
                LogManager.ErrorNoUpload($"Network request '{Name}' callback failed: {ex.Message}");
            }
        }

        private static HttpClient CreateHttpClient()
        {
            SocketsHttpHandler handler = new()
            {
                AutomaticDecompression = DecompressionMethods.All,
                ConnectTimeout = TimeSpan.FromSeconds(15),
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                MaxConnectionsPerServer = 16
            };

            HttpClient client = new(handler, disposeHandler: true)
            {
                Timeout = System.Threading.Timeout.InfiniteTimeSpan
            };

            client.DefaultRequestHeaders.UserAgent.ParseAdd($"SEUtilityTools/{Program.Version}");
            return client;
        }
    }
}