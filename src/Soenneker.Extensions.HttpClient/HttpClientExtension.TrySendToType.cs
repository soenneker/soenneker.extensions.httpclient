using System;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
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
    /// Attempts to send and deserialize an HTTP request, returning null when the request or conversion cannot produce the requested type.
    /// </summary>
    /// <typeparam name="TResponse">The expected response payload type.</typeparam>
    /// <param name="client">The HTTP client used to send the request.</param>
    /// <param name="uri">The destination URI.</param>
    /// <param name="logger">An optional logger for request and conversion failures.</param>
    /// <param name="cancellationToken">Signals that the asynchronous operation should stop.</param>
    /// <returns>The deserialized value, or null when it cannot be obtained.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static async ValueTask<TResponse?> TrySendToType<TResponse>(this System.Net.Http.HttpClient client, string uri, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        using var request = new System.Net.Http.HttpRequestMessage(HttpMethod.Get, uri);
        return await client.TrySendToType<TResponse>(request, logger, cancellationToken).NoSync();
    }

    /// <summary>
    /// Attempts to send and deserialize an HTTP request, returning null when the request or conversion cannot produce the requested type.
    /// </summary>
    /// <typeparam name="TResponse">The expected response payload type.</typeparam>
    /// <param name="client">The HTTP client used to send the request.</param>
    /// <param name="httpMethod">The HTTP method used when constructing the request.</param>
    /// <param name="uri">The destination URI.</param>
    /// <param name="request">The request payload, or a prepared request message for the matching overload.</param>
    /// <param name="logger">An optional logger for request and conversion failures.</param>
    /// <param name="cancellationToken">Signals that the asynchronous operation should stop.</param>
    /// <returns>The deserialized value, or null when it cannot be obtained.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static async ValueTask<TResponse?> TrySendToType<TResponse>(this System.Net.Http.HttpClient client, HttpMethod httpMethod, string uri, object? request = null,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);

        if (request != null)
            requestMessage.Content = request.TryToHttpContent(GetJsonTypeInfo<object>());

        return await client.TrySendToType<TResponse>(requestMessage, logger, cancellationToken).NoSync();
    }

    /// <summary>
    /// Attempts to send and deserialize an HTTP request, returning null when the request or conversion cannot produce the requested type.
    /// </summary>
    /// <typeparam name="TResponse">The expected response payload type.</typeparam>
    /// <param name="client">The HTTP client used to send the request.</param>
    /// <param name="request">The request payload, or a prepared request message for the matching overload.</param>
    /// <param name="logger">An optional logger for request and conversion failures.</param>
    /// <param name="cancellationToken">Signals that the asynchronous operation should stop.</param>
    /// <returns>The deserialized value, or null when it cannot be obtained.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static ValueTask<TResponse?> TrySendToType<TResponse>(this System.Net.Http.HttpClient client, System.Net.Http.HttpRequestMessage request, ILogger? logger,
        CancellationToken cancellationToken = default)
    {
        return TrySendToTypeCore<TResponse>(client, request, null, GetJsonTypeInfo<TResponse>, logger, cancellationToken);
    }

    /// <summary>
    /// Attempts to send a GET request using the supplied JSON metadata. Returns the default value on failure.
    /// </summary>
    public static ValueTask<TResponse?> TrySendToType<TResponse>(this System.Net.Http.HttpClient client,
        JsonTypeInfo<TResponse> responseTypeInfo, string uri,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        return client.TrySendToType(responseTypeInfo, HttpMethod.Get, uri, logger, cancellationToken);
    }

    /// <summary>
    /// Attempts to send a request without a body using the supplied JSON metadata. Returns the default value on failure.
    /// </summary>
    public static async ValueTask<TResponse?> TrySendToType<TResponse>(this System.Net.Http.HttpClient client,
        JsonTypeInfo<TResponse> responseTypeInfo, HttpMethod httpMethod, string uri,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);

        return await client.TrySendToType(responseTypeInfo, requestMessage, logger, cancellationToken).NoSync();
    }

    /// <summary>
    /// Attempts to send a JSON request using the supplied JSON metadata. Returns the default value on failure.
    /// </summary>
    public static async ValueTask<TResponse?> TrySendToType<TRequest, TResponse>(this System.Net.Http.HttpClient client,
        HttpMethod httpMethod, string uri, TRequest request,
        JsonTypeInfo<TRequest> requestTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestTypeInfo);
        ArgumentNullException.ThrowIfNull(responseTypeInfo);
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);
        if (request is not null)
        {
            requestMessage.Content = request.TryToHttpContent(requestTypeInfo, logger);
            if (requestMessage.Content is null)
                return default;
        }

        return await client.TrySendToType(responseTypeInfo, requestMessage, logger, cancellationToken).NoSync();
    }

    /// <summary>
    /// Attempts to send a caller-owned request using the supplied JSON metadata. Returns the default value on failure.
    /// </summary>
    public static ValueTask<TResponse?> TrySendToType<TResponse>(this System.Net.Http.HttpClient client,
        JsonTypeInfo<TResponse> responseTypeInfo, System.Net.Http.HttpRequestMessage request,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(responseTypeInfo);
        return TrySendToTypeCore(client, request, responseTypeInfo, null, logger, cancellationToken);
    }

    private static async ValueTask<TResponse?> TrySendToTypeCore<TResponse>(System.Net.Http.HttpClient client, System.Net.Http.HttpRequestMessage request,
        JsonTypeInfo<TResponse>? responseTypeInfo, Func<JsonTypeInfo<TResponse>>? legacyTypeInfo,
        ILogger? logger, CancellationToken cancellationToken)
    {
        string? responseContent = null;

        try
        {
            using System.Net.Http.HttpResponseMessage response = await client.SendAsync(request, cancellationToken).NoSync();

            if (!response.IsSuccessStatusCode)
            {
                LogUnsuccessful(logger, request.RequestUri, response.StatusCode);
                return default;
            }

            return await response.ToStrict<TResponse>(responseTypeInfo ?? legacyTypeInfo!(), cancellationToken: cancellationToken).NoSync();
        }
        catch (OperationCanceledException)
        {
            logger?.LogWarning("HTTP request to {uri} was canceled.", request.RequestUri);
            return default;
        }
        catch (JsonException jsonEx)
        {
            logger?.LogError(jsonEx, "Deserialization exception for type ({type}), content: {responseContent}", typeof(TResponse).Name, responseContent);
            return default;
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "Exception occurred while sending HTTP request or reading response.");
            return default;
        }
    }
}
