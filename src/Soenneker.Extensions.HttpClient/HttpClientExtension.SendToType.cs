using System;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http;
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
    /// Sends an HTTP request, requires a successful response, and deserializes its payload to the requested type.
    /// </summary>
    /// <typeparam name="TResponse">The expected response payload type.</typeparam>
    /// <param name="client">The HTTP client used to send the request.</param>
    /// <param name="uri">The destination URI.</param>
    /// <param name="logger">An optional logger for request and conversion failures.</param>
    /// <param name="cancellationToken">Signals that the asynchronous operation should stop.</param>
    /// <returns>The deserialized response value.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static async ValueTask<TResponse> SendToType<TResponse>(this System.Net.Http.HttpClient client, string uri, ILogger? logger = null,
        CancellationToken cancellationToken = default)
    {
        using var request = new System.Net.Http.HttpRequestMessage(HttpMethod.Get, uri);
        return await client.SendToType<TResponse>(request, logger, cancellationToken).NoSync();
    }

    /// <summary>
    /// Sends an HTTP request, requires a successful response, and deserializes its payload to the requested type.
    /// </summary>
    /// <typeparam name="TResponse">The expected response payload type.</typeparam>
    /// <param name="client">The HTTP client used to send the request.</param>
    /// <param name="httpMethod">The HTTP method used when constructing the request.</param>
    /// <param name="uri">The destination URI.</param>
    /// <param name="request">The request payload, or a prepared request message for the matching overload.</param>
    /// <param name="logger">An optional logger for request and conversion failures.</param>
    /// <param name="cancellationToken">Signals that the asynchronous operation should stop.</param>
    /// <returns>The deserialized response value.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static async ValueTask<TResponse> SendToType<TResponse>(this System.Net.Http.HttpClient client, HttpMethod httpMethod, string uri, object? request = null,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);

        if (request != null)
            requestMessage.Content = request.ToHttpContent(GetJsonTypeInfo<object>());

        return await client.SendToType<TResponse>(requestMessage, logger, cancellationToken).NoSync();
    }

    /// <summary>
    /// Sends an HTTP request, requires a successful response, and deserializes its payload to the requested type.
    /// </summary>
    /// <typeparam name="TResponse">The expected response payload type.</typeparam>
    /// <param name="client">The HTTP client used to send the request.</param>
    /// <param name="request">The request payload, or a prepared request message for the matching overload.</param>
    /// <param name="logger">An optional logger for request and conversion failures.</param>
    /// <param name="cancellationToken">Signals that the asynchronous operation should stop.</param>
    /// <returns>The deserialized response value.</returns>
    [RequiresUnreferencedCode("JSON serialization uses reflection and may require types removed by trimming.")]
    [RequiresDynamicCode("JSON serialization may require runtime code generation.")]
    public static ValueTask<TResponse> SendToType<TResponse>(this System.Net.Http.HttpClient client, System.Net.Http.HttpRequestMessage request, ILogger? logger,
        CancellationToken cancellationToken = default)
    {
        return SendToTypeCore<TResponse>(client, request, null, GetJsonTypeInfo<TResponse>, logger, cancellationToken);
    }

    /// <summary>
    /// Sends a GET request using the supplied JSON metadata.
    /// </summary>
    public static ValueTask<TResponse> SendToType<TResponse>(this System.Net.Http.HttpClient client,
        JsonTypeInfo<TResponse> responseTypeInfo, string uri,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        return client.SendToType(responseTypeInfo, HttpMethod.Get, uri, logger, cancellationToken);
    }

    /// <summary>
    /// Sends a request without a body using the supplied JSON metadata.
    /// </summary>
    public static async ValueTask<TResponse> SendToType<TResponse>(this System.Net.Http.HttpClient client,
        JsonTypeInfo<TResponse> responseTypeInfo, HttpMethod httpMethod, string uri,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);

        return await client.SendToType(responseTypeInfo, requestMessage, logger, cancellationToken).NoSync();
    }

    /// <summary>
    /// Sends a JSON request using the supplied JSON metadata.
    /// </summary>
    public static async ValueTask<TResponse> SendToType<TRequest, TResponse>(this System.Net.Http.HttpClient client,
        HttpMethod httpMethod, string uri, TRequest request,
        JsonTypeInfo<TRequest> requestTypeInfo, JsonTypeInfo<TResponse> responseTypeInfo,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestTypeInfo);
        ArgumentNullException.ThrowIfNull(responseTypeInfo);
        using var requestMessage = new System.Net.Http.HttpRequestMessage(httpMethod, uri);
        if (request is not null)
            requestMessage.Content = request.ToHttpContent(requestTypeInfo);

        return await client.SendToType(responseTypeInfo, requestMessage, logger, cancellationToken).NoSync();
    }

    /// <summary>
    /// Sends a caller-owned request using the supplied JSON metadata.
    /// </summary>
    public static ValueTask<TResponse> SendToType<TResponse>(this System.Net.Http.HttpClient client,
        JsonTypeInfo<TResponse> responseTypeInfo, System.Net.Http.HttpRequestMessage request,
        ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(responseTypeInfo);
        return SendToTypeCore(client, request, responseTypeInfo, null, logger, cancellationToken);
    }

    private static async ValueTask<TResponse> SendToTypeCore<TResponse>(System.Net.Http.HttpClient client, System.Net.Http.HttpRequestMessage request,
        JsonTypeInfo<TResponse>? responseTypeInfo, Func<JsonTypeInfo<TResponse>>? legacyTypeInfo,
        ILogger? logger, CancellationToken cancellationToken)
    {
        using System.Net.Http.HttpResponseMessage response = await client.SendAsync(request, cancellationToken).NoSync();

        if (!response.IsSuccessStatusCode)
            LogUnsuccessful(logger, request.RequestUri, response.StatusCode);

        response.EnsureSuccessStatusCode();
        return await response.ToStrict<TResponse>(responseTypeInfo ?? legacyTypeInfo!(), logger, cancellationToken).NoSync();
    }
}
