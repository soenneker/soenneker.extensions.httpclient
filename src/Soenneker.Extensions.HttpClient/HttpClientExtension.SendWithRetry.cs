using System.Diagnostics.CodeAnalysis;
using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Soenneker.Extensions.HttpRequestMessage;
using Soenneker.Extensions.Object;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;
using Soenneker.Utils.MemoryStream.Abstract;
using Soenneker.Utils.Random;

namespace Soenneker.Extensions.HttpClient;

/// <summary>
/// Represents the http client extension.
/// </summary>
public static partial class HttpClientExtension
{
    /// <summary>
    /// Sends an HTTP GET request to the specified URI with retry logic, using exponential backoff and optional jitter for delays between retries.
    /// </summary>
    /// <param name="client">The <see cref="System.Net.Http.HttpClient"/> instance used to send the HTTP GET request.</param>
    /// <param name="uri">The URI the request is sent to.</param>
    /// <param name="numberOfRetries">Optional. The number of times to retry the request in case of failure. Defaults to 2.</param>
    /// <param name="logger">Optional. The logger used to log warnings and errors during the request and retry process. Can be null if logging is not required.</param>
    /// <param name="baseDelay">Optional. The initial delay for the exponential backoff calculation between retries. If not provided, defaults to a system-defined value. Subsequent retries exponentially increase the delay based on this initial value.</param>
    /// <param name="memoryStreamUtil"></param>
    /// <param name="log"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>Sends an HTTP GET request to the specified URI with retry logic, using exponential backoff and optional jitter for delays between retries.</returns>
    public static async ValueTask<System.Net.Http.HttpResponseMessage> SendWithRetry(this System.Net.Http.HttpClient client, string uri,
        int numberOfRetries = 2, ILogger? logger = null, TimeSpan? baseDelay = null, IMemoryStreamUtil? memoryStreamUtil = null, bool log = true,
        CancellationToken cancellationToken = default)
    {
        using var request = new System.Net.Http.HttpRequestMessage(HttpMethod.Get, uri);
        return await client.SendWithRetry(request, numberOfRetries, logger, baseDelay, memoryStreamUtil, log, cancellationToken)
                           .NoSync();
    }

    /// <summary>
    /// Sends an HTTP request with the specified method, URI, and request body, incorporating retry logic with exponential backoff and optional jitter for delays between retries.
    /// </summary>
    /// <param name="client">The <see cref="System.Net.Http.HttpClient"/> instance used to send the HTTP request.</param>
    /// <param name="httpMethod">The HTTP method to be used for the request.</param>
    /// <param name="uri">The URI the request is sent to.</param>
    /// <param name="request">The request body to be serialized and sent with the request.</param>
    /// <param name="numberOfRetries">Optional. The number of times to retry the request in case of failure. Defaults to 2.</param>
    /// <param name="logger">Optional. The logger used to log warnings, errors, and retry operations during the process. Can be null if logging is not desired.</param>
    /// <param name="baseDelay">Optional. The initial delay for the exponential backoff calculation between retries. If not provided, defaults to a system-defined value. Each subsequent retry exponentially increases the delay based on this initial value.</param>
    /// <param name="memoryStreamUtil"></param>
    /// <param name="log"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>Sends an HTTP request with the specified method, URI, and request body, incorporating retry logic with exponential backoff and optional jitter for delays between retries.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static async ValueTask<System.Net.Http.HttpResponseMessage> SendWithRetry(this System.Net.Http.HttpClient client, HttpMethod httpMethod, string uri,
        object? request = null, int numberOfRetries = 2, ILogger? logger = null, TimeSpan? baseDelay = null, IMemoryStreamUtil? memoryStreamUtil = null,
        bool log = true, CancellationToken cancellationToken = default)
    {
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);

        if (request != null)
            requestMessage.Content = request.ToHttpContent(GetJsonTypeInfo<object>());

        return await client.SendWithRetry(requestMessage, numberOfRetries, logger, baseDelay, memoryStreamUtil, log, cancellationToken)
                           .NoSync();
    }

    /// <summary>
    /// Sends an HTTP request with retry logic, using exponential backoff and optional jitter for delays between retries.
    /// This method retries the request upon encountering specific exceptions or non-success HTTP response codes.
    /// </summary>
    /// <param name="client">The <see cref="System.Net.Http.HttpClient"/> instance used to send the request.</param>
    /// <param name="request">The <see cref="HttpRequestMessage"/> representing the HTTP request to be sent.</param>
    /// <param name="numberOfRetries">Optional. The number of times to retry the request in case of failure. Defaults to 2.</param>
    /// <param name="logger">Optional. The logger used to log warnings and errors. Can be null if logging is not required.</param>
    /// <param name="baseDelay">Optional. The initial delay for the exponential backoff calculation. If not provided, defaults to 2 seconds. Subsequent retries double the delay time.</param>
    /// <param name="memoryStreamUtil"></param>
    /// <param name="log"></param>
    /// <param name="cancellationToken"></param>
    /// <returns>A <see cref="ValueTask{TResponse}"/> that represents the asynchronous operation, containing the deserialized response if successful, or null if the request ultimately fails after all retries.</returns>
    /// <remarks>
    /// This method retries requests upon encountering an <see cref="HttpRequestException"/>, <see cref="JsonException"/>, or <see cref="InvalidOperationException"/> (the latter representing non-success status codes).
    /// Each retry delay is calculated based on exponential backoff strategy with optional jitter to prevent retry storms in distributed systems.
    /// </remarks>
    public static async ValueTask<System.Net.Http.HttpResponseMessage> SendWithRetry(this System.Net.Http.HttpClient client,
        System.Net.Http.HttpRequestMessage request, int numberOfRetries = 2, ILogger? logger = null, TimeSpan? baseDelay = null,
        IMemoryStreamUtil? memoryStreamUtil = null, bool log = true, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(numberOfRetries);
        TimeSpan initialDelay = baseDelay ?? TimeSpan.FromSeconds(2);

        for (var retryAttempt = 0;;)
        {
            Exception? failure = null;
            System.Net.HttpStatusCode statusCode = default;

            try
            {
                using System.Net.Http.HttpRequestMessage clonedRequest = await request.Clone(memoryStreamUtil, cancellationToken: cancellationToken).NoSync();
                System.Net.Http.HttpResponseMessage response = await client.SendAsync(clonedRequest, cancellationToken).NoSync();

                if (response.IsSuccessStatusCode)
                    return response;

                statusCode = response.StatusCode;
                response.Dispose();
                if (retryAttempt >= numberOfRetries)
                    throw new InvalidOperationException($"HTTP request failed with status code: {statusCode}");
            }
            catch (Exception exception) when ((exception is HttpRequestException or InvalidOperationException) && retryAttempt < numberOfRetries)
            {
                failure = exception;
            }

            TimeSpan delay = GetRetryDelay(initialDelay, ++retryAttempt);
            if (log && logger?.IsEnabled(LogLevel.Warning) == true)
                LogRetry(logger, retryAttempt, delay, failure, statusCode);

            await System.Threading.Tasks.Task.Delay(delay, cancellationToken).NoSync();
        }
    }

    private static TimeSpan GetRetryDelay(TimeSpan initialDelay, int attempt) =>
        initialDelay * Math.Pow(2, attempt - 1) + TimeSpan.FromMilliseconds(RandomUtil.Next(0, 1000));

    private static void LogRetry(ILogger logger, int attempt, TimeSpan delay, Exception? failure, System.Net.HttpStatusCode statusCode)
    {
        string message = failure?.Message ?? $"HTTP request failed with status code: {statusCode}";
        logger.LogWarning("HTTP Attempt {retryAttempt}: Retrying after {timespan} seconds due to error: {message}", attempt,
            delay.TotalSeconds, message);
    }
}
