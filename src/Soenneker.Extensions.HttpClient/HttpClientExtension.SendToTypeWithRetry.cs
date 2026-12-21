using System;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Soenneker.Extensions.HttpRequestMessage;
using Soenneker.Extensions.HttpResponseMessage;
using Soenneker.Extensions.Object;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;

namespace Soenneker.Extensions.HttpClient;

/// <summary>
/// Represents the http client extension.
/// </summary>
public static partial class HttpClientExtension
{
    /// <summary>
    /// Sends an HTTP GET request to the specified URI with retry logic, using exponential backoff and optional jitter for delays between retries.
    /// </summary>
    /// <typeparam name="TResponse">The type into which the HTTP response content will be deserialized. It is expected that the response can be deserialized into this type.</typeparam>
    /// <param name="client">The <see cref="System.Net.Http.HttpClient"/> instance used to send the HTTP GET request.</param>
    /// <param name="uri">The URI the request is sent to.</param>
    /// <param name="numberOfRetries">Optional. The number of times to retry the request in case of failure. Defaults to 2.</param>
    /// <param name="logger">Optional. The logger used to log warnings and errors during the request and retry process. Can be null if logging is not required.</param>
    /// <param name="baseDelay">Optional. The initial delay for the exponential backoff calculation between retries. If not provided, defaults to a system-defined value. Subsequent retries exponentially increase the delay based on this initial value.</param>
    /// <param name="log"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>Sends an HTTP GET request to the specified URI with retry logic, using exponential backoff and optional jitter for delays between retries.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static async ValueTask<TResponse> SendToTypeWithRetry<TResponse>(this System.Net.Http.HttpClient client, string uri, int numberOfRetries = 2, ILogger? logger = null,
        TimeSpan? baseDelay = null, bool log = true, CancellationToken cancellationToken = default)
    {
        using var request = new System.Net.Http.HttpRequestMessage(HttpMethod.Get, uri);
        return await client.SendToTypeWithRetry<TResponse>(request, numberOfRetries, logger, baseDelay, log, cancellationToken).NoSync();
    }

    /// <summary>
    /// Sends an HTTP request with the specified method, URI, and request body, incorporating retry logic with exponential backoff and optional jitter for delays between retries.
    /// </summary>
    /// <typeparam name="TResponse">The type into which the HTTP response content will be deserialized. It is expected that the response can be deserialized into this type.</typeparam>
    /// <param name="client">The <see cref="System.Net.Http.HttpClient"/> instance used to send the HTTP request.</param>
    /// <param name="httpMethod">The HTTP method to be used for the request.</param>
    /// <param name="uri">The URI the request is sent to.</param>
    /// <param name="request">The request body to be serialized and sent with the request.</param>
    /// <param name="numberOfRetries">Optional. The number of times to retry the request in case of failure. Defaults to 2.</param>
    /// <param name="logger">Optional. The logger used to log warnings, errors, and retry operations during the process. Can be null if logging is not desired.</param>
    /// <param name="baseDelay">Optional. The initial delay for the exponential backoff calculation between retries. If not provided, defaults to a system-defined value. Each subsequent retry exponentially increases the delay based on this initial value.</param>
    /// <param name="log"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>Sends an HTTP request with the specified method, URI, and request body, incorporating retry logic with exponential backoff and optional jitter for delays between retries.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static async ValueTask<TResponse> SendToTypeWithRetry<TResponse>(this System.Net.Http.HttpClient client, HttpMethod httpMethod, string uri, object? request = null,
        int numberOfRetries = 2, ILogger? logger = null, TimeSpan? baseDelay = null, bool log = true, CancellationToken cancellationToken = default)
    {
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);

        if (request != null)
            requestMessage.Content = request.ToHttpContent(GetJsonTypeInfo<object>());

        return await client.SendToTypeWithRetry<TResponse>(requestMessage, numberOfRetries, logger, baseDelay, log, cancellationToken).NoSync();
    }

    /// <summary>
    /// Sends an HTTP request with retry logic, using exponential backoff and optional jitter for delays between retries.
    /// This method retries the request upon encountering specific exceptions or non-success HTTP response codes.
    /// </summary>
    /// <typeparam name="TResponse">The type into which the HTTP response content will be deserialized.</typeparam>
    /// <param name="client">The <see cref="System.Net.Http.HttpClient"/> instance used to send the request.</param>
    /// <param name="request">The <see cref="HttpRequestMessage"/> representing the HTTP request to be sent.</param>
    /// <param name="numberOfRetries">Optional. The number of times to retry the request in case of failure. Defaults to 2.</param>
    /// <param name="logger">Optional. The logger used to log warnings and errors. Can be null if logging is not required.</param>
    /// <param name="baseDelay">Optional. The initial delay for the exponential backoff calculation. If not provided, defaults to 2 seconds. Subsequent retries double the delay time.</param>
    /// <param name="log"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>A <see cref="ValueTask{TResponse}"/> that represents the asynchronous operation, containing the deserialized response if successful, or null if the request ultimately fails after all retries.</returns>
    /// <remarks>
    /// This method retries requests upon encountering an <see cref="HttpRequestException"/>, <see cref="JsonException"/>, or <see cref="InvalidOperationException"/> (the latter representing non-success status codes).
    /// Each retry delay is calculated based on exponential backoff strategy with optional jitter to prevent retry storms in distributed systems.
    /// </remarks>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static ValueTask<TResponse> SendToTypeWithRetry<TResponse>(this System.Net.Http.HttpClient client, System.Net.Http.HttpRequestMessage request,
        int numberOfRetries = 2, ILogger? logger = null, TimeSpan? baseDelay = null, bool log = true, CancellationToken cancellationToken = default)
    {
        return SendToTypeWithRetryCore<TResponse>(client, request, null, GetJsonTypeInfo<TResponse>, numberOfRetries, logger, baseDelay, log, cancellationToken);
    }

    /// <summary>
    /// Sends a GET request with retries using the supplied JSON metadata.
    /// </summary>
    public static ValueTask<TResponse> SendToTypeWithRetry<TResponse>(this System.Net.Http.HttpClient client,
        JsonTypeInfo<TResponse> responseTypeInfo, string uri,
        int numberOfRetries = 2, ILogger? logger = null, TimeSpan? baseDelay = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        return client.SendToTypeWithRetry(responseTypeInfo, HttpMethod.Get, uri, numberOfRetries, logger, baseDelay, log, cancellationToken);
    }

    /// <summary>
    /// Sends a bodyless request with retries using the supplied JSON metadata.
    /// </summary>
    public static async ValueTask<TResponse> SendToTypeWithRetry<TResponse>(this System.Net.Http.HttpClient client,
        JsonTypeInfo<TResponse> responseTypeInfo, HttpMethod httpMethod, string uri,
        int numberOfRetries = 2, ILogger? logger = null, TimeSpan? baseDelay = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);

        return await client.SendToTypeWithRetry(responseTypeInfo, requestMessage, numberOfRetries, logger, baseDelay, log, cancellationToken).NoSync();
    }

    /// <summary>
    /// Sends a JSON request with retries using the supplied JSON metadata.
    /// </summary>
    public static async ValueTask<TResponse> SendToTypeWithRetry<TRequest, TResponse>(this System.Net.Http.HttpClient client,
        HttpMethod httpMethod, string uri, TRequest request,
        JsonTypeInfo<TRequest> requestTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo,
        int numberOfRetries = 2, ILogger? logger = null, TimeSpan? baseDelay = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestTypeInfo);
        ArgumentNullException.ThrowIfNull(responseTypeInfo);
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);
        if (request is not null)
            requestMessage.Content = request.ToHttpContent(requestTypeInfo);

        return await client.SendToTypeWithRetry(responseTypeInfo, requestMessage, numberOfRetries, logger, baseDelay, log, cancellationToken).NoSync();
    }

    /// <summary>
    /// Sends a caller-owned request with retries using the supplied JSON metadata.
    /// </summary>
    public static ValueTask<TResponse> SendToTypeWithRetry<TResponse>(this System.Net.Http.HttpClient client,
        JsonTypeInfo<TResponse> responseTypeInfo, System.Net.Http.HttpRequestMessage request,
        int numberOfRetries = 2, ILogger? logger = null, TimeSpan? baseDelay = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(responseTypeInfo);
        return SendToTypeWithRetryCore(client, request, responseTypeInfo, null, numberOfRetries, logger, baseDelay, log, cancellationToken);
    }

    private static async ValueTask<TResponse> SendToTypeWithRetryCore<TResponse>(System.Net.Http.HttpClient client, System.Net.Http.HttpRequestMessage request,
        JsonTypeInfo<TResponse>? responseTypeInfo, Func<JsonTypeInfo<TResponse>>? legacyTypeInfo,
        int numberOfRetries, ILogger? logger, TimeSpan? baseDelay, bool log,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(numberOfRetries);
        TimeSpan initialDelay = baseDelay ?? TimeSpan.FromSeconds(2);

        // Cloning content repeatedly can drain a cached stream. Snapshot once and give each attempt its own content.
        byte[]? body = null;
        for (var retryAttempt = 0;;)
        {
            Exception? failure = null;
            System.Net.HttpStatusCode statusCode = default;

            try
            {
                if (numberOfRetries > 0 && request.Content is not null)
                    body ??= await request.Content.ReadAsByteArrayAsync(cancellationToken).NoSync();

                using System.Net.Http.HttpRequestMessage clonedRequest = body is null
                    ? await request.Clone(cancellationToken: cancellationToken).NoSync()
                    : CreateRetryRequest(request, body);

                using System.Net.Http.HttpResponseMessage response = await client.SendAsync(clonedRequest, cancellationToken).NoSync();

                statusCode = response.StatusCode;
                if (response.IsSuccessStatusCode)
                {
                    try
                    {
                        TResponse? result = await response.To<TResponse>(responseTypeInfo ?? legacyTypeInfo!(), logger, cancellationToken).NoSync();

                        if (result != null)
                            return result;

                        if (logger is not null || retryAttempt >= numberOfRetries)
                            throw new JsonException($"Deserialization of type ({typeof(TResponse).Name}) resulted in null");
                    }
                    catch (JsonException jsonEx)
                    {
                        logger?.LogError(jsonEx, "Deserialization exception for type ({type})", typeof(TResponse).Name);
                        throw new JsonException($"Deserialization of type ({typeof(TResponse).Name}) failed");
                    }
                    catch (Exception ex)
                    {
                        logger?.LogError(ex, "General exception reading content");
                        throw;
                    }
                }
                else if (retryAttempt >= numberOfRetries)
                {
                    throw new InvalidOperationException($"HTTP request failed with status code: {statusCode}");
                }
            }
            catch (Exception exception) when ((exception is HttpRequestException or JsonException or InvalidOperationException) && retryAttempt < numberOfRetries)
            {
                failure = exception;
            }

            TimeSpan delay = GetRetryDelay(initialDelay, ++retryAttempt);
            if (log && logger?.IsEnabled(LogLevel.Warning) == true)
                LogRetry(logger, retryAttempt, delay, failure, statusCode);

            await System.Threading.Tasks.Task.Delay(delay, cancellationToken).NoSync();
        }
    }

    private static System.Net.Http.HttpRequestMessage CreateRetryRequest(System.Net.Http.HttpRequestMessage original, byte[] body)
    {
        var copy = new System.Net.Http.HttpRequestMessage(original.Method, original.RequestUri)
        {
            Version = original.Version,
            VersionPolicy = original.VersionPolicy,
            Content = new ByteArrayContent(body)
        };

        foreach (var option in original.Options)
            copy.Options.Set(new HttpRequestOptionsKey<object?>(option.Key), option.Value);
        CopyRetryHeaders(original.Headers, copy.Headers);
        CopyRetryHeaders(original.Content!.Headers, copy.Content.Headers);
        return copy;
    }

    private static void CopyRetryHeaders(System.Net.Http.Headers.HttpHeaders source, System.Net.Http.Headers.HttpHeaders destination)
    {
        foreach (var header in source.NonValidated)
        {
            foreach (string value in header.Value)
            {
                // Raw header enumeration can include invalid values skipped by the parsed view.
                if (!value.AsSpan().ContainsAny('\r', '\n', '\0'))
                    destination.TryAddWithoutValidation(header.Key, value);
            }
        }
    }
}
