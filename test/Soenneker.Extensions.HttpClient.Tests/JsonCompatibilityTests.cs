using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using AwesomeAssertions;

namespace Soenneker.Extensions.HttpClient.Tests;

public class JsonCompatibilityTests
{
    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async System.Threading.Tasks.ValueTask Object_request_and_typed_response_preserve_web_serialization(bool trySend, CancellationToken cancellationToken)
    {
        using var handler = new JsonResponseHandler(HttpStatusCode.OK);
        using var client = new System.Net.Http.HttpClient(handler);
        object request = new Payload { DisplayName = "request" };

        Payload? response = trySend
            ? await client.TrySendToType<Payload>(HttpMethod.Post, "https://example.test/payload", request, cancellationToken: cancellationToken)
            : await client.SendToType<Payload>(HttpMethod.Post, "https://example.test/payload", request, cancellationToken: cancellationToken);

        response.Should().NotBeNull();
        response!.DisplayName.Should().Be("response");
        using JsonDocument body = JsonDocument.Parse(handler.RequestBody!);
        body.RootElement.GetProperty("displayName").GetString().Should().Be("request");
        handler.ContentType.Should().Be("application/json");
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Typed_error_response_is_deserialized(CancellationToken cancellationToken)
    {
        using var client = new System.Net.Http.HttpClient(new JsonResponseHandler(HttpStatusCode.BadRequest));

        var (success, error) = await client.SendWithError<Payload, Payload>("https://example.test/payload", cancellationToken: cancellationToken);

        success.Should().BeNull();
        error.Should().NotBeNull();
        error!.DisplayName.Should().Be("response");
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(true, false)]
    [Arguments(false, true)]
    [Arguments(true, true)]
    public async System.Threading.Tasks.ValueTask Generated_metadata_controls_both_directions(bool trySend, bool retry, CancellationToken cancellationToken)
    {
        using var handler = new JsonResponseHandler(HttpStatusCode.OK, """{"display_name":"response"}""");
        using var client = new System.Net.Http.HttpClient(handler);
        var request = new Payload { DisplayName = "request" };
        var info = HttpTestJsonContext.Default.Payload;
        const string uri = "https://example.test/payload";

        Payload? response = (trySend, retry) switch
        {
            (true, true) => await client.TrySendToTypeWithRetry(HttpMethod.Post, uri, request, info, info, cancellationToken: cancellationToken),
            (false, true) => await client.SendToTypeWithRetry(HttpMethod.Post, uri, request, info, info, cancellationToken: cancellationToken),
            (true, false) => await client.TrySendToType(HttpMethod.Post, uri, request, info, info, cancellationToken: cancellationToken),
            _ => await client.SendToType(HttpMethod.Post, uri, request, info, info, cancellationToken: cancellationToken)
        };

        response?.DisplayName.Should().Be("response");
        handler.RequestBody.Should().Be("""{"display_name":"request"}""");
        handler.ContentType.Should().Be("application/json");
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Generated_metadata_retries_a_failed_request_and_preserves_the_original(CancellationToken cancellationToken)
    {
        using var handler = new JsonResponseHandler(HttpStatusCode.OK, """{"display_name":"response"}""", failFirst: true);
        using var client = new System.Net.Http.HttpClient(handler);
        using var request = new System.Net.Http.HttpRequestMessage(HttpMethod.Post, "https://example.test/payload")
        {
            Content = new StringContent("original")
        };

        request.Headers.Add("X-Test", new[] { "one", "two" });
        request.Content.Headers.Add("X-Body", new[] { "first", "second" });
        var response = await client.SendToTypeWithRetry(HttpTestJsonContext.Default.Payload, request, 1,
            baseDelay: System.TimeSpan.Zero, cancellationToken: cancellationToken);

        handler.Attempts.Should().Be(2);
        handler.RequestHeaders.Should().Be("one,two");
        handler.BodyHeaders.Should().Be("first,second");
        response.DisplayName.Should().Be("response");
        handler.RequestBody.Should().Be("original");
        (await request.Content.ReadAsStringAsync(cancellationToken)).Should().Be("original");
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Generated_metadata_preserves_try_and_strict_failure_behavior(CancellationToken cancellationToken)
    {
        using var client = new System.Net.Http.HttpClient(new JsonResponseHandler(HttpStatusCode.BadRequest));
        var info = HttpTestJsonContext.Default.Payload;
        const string uri = "https://example.test/payload";

        (await client.TrySendToType(info, uri, cancellationToken: cancellationToken)).Should().BeNull();
        (await client.TrySendToTypeWithRetry(info, uri, 0, cancellationToken: cancellationToken)).Should().BeNull();
        await Assert.That(async () => await client.SendToType(info, uri, cancellationToken: cancellationToken))
            .Throws<System.Net.Http.HttpRequestException>();
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Raw_retry_reports_last_status_after_exhaustion(CancellationToken cancellationToken)
    {
        using var handler = new JsonResponseHandler(HttpStatusCode.BadRequest, failFirst: true);
        using var client = new System.Net.Http.HttpClient(handler);
        using var request = new System.Net.Http.HttpRequestMessage(HttpMethod.Get, "https://example.test/retry");

        try
        {
            using var response = await client.SendWithRetry(request, 1, baseDelay: System.TimeSpan.Zero, cancellationToken: cancellationToken);
        }
        catch (System.InvalidOperationException ex)
        {
            ex.Message.Should().Be("HTTP request failed with status code: BadRequest");
            handler.Attempts.Should().Be(2);
            return;
        }

        throw new System.Exception("Expected the final HTTP status to be reported.");
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Result_retry_recovers_after_transient_status(CancellationToken cancellationToken)
    {
        using var handler = new JsonResponseHandler(HttpStatusCode.OK, failFirst: true);
        using var client = new System.Net.Http.HttpClient(handler);
        using var request = new System.Net.Http.HttpRequestMessage(HttpMethod.Get, "https://example.test/retry");

        var result = await client.SendToResultWithRetry<Payload>(request, 1, baseDelay: System.TimeSpan.Zero, cancellationToken: cancellationToken);
        result.StatusCode.Should().Be(200);
        handler.Attempts.Should().Be(2);
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Typed_retry_preserves_final_json_error_for_empty_content(CancellationToken cancellationToken)
    {
        using var handler = new JsonResponseHandler(HttpStatusCode.OK, "");
        using var client = new System.Net.Http.HttpClient(handler);
        using var request = new System.Net.Http.HttpRequestMessage(HttpMethod.Get, "https://example.test/retry");

        await Assert.That(async () => await client.SendToTypeWithRetry(HttpTestJsonContext.Default.Payload, request, 1,
            baseDelay: System.TimeSpan.Zero, cancellationToken: cancellationToken)).Throws<JsonException>();
        handler.Attempts.Should().Be(2);
    }

    [Test]
    public async System.Threading.Tasks.ValueTask Canceled_retry_does_not_send_another_attempt()
    {
        using var source = new CancellationTokenSource();
        using var handler = new JsonResponseHandler(HttpStatusCode.ServiceUnavailable) { AfterSend = source.Cancel };
        using var client = new System.Net.Http.HttpClient(handler);
        using var request = new System.Net.Http.HttpRequestMessage(HttpMethod.Get, "https://example.test/retry");

        await Assert.That(async () => await client.SendWithRetry(request, 2, cancellationToken: source.Token))
            .Throws<System.OperationCanceledException>();
        handler.Attempts.Should().Be(1);
    }

    public sealed class Payload
    {
        public string? DisplayName { get; set; }
    }

    private sealed class JsonResponseHandler(HttpStatusCode statusCode, string json = """{"displayName":"response"}""", bool failFirst = false) : HttpMessageHandler
    {
        public string? RequestHeaders { get; private set; }
        public string? BodyHeaders { get; private set; }
        public System.Action? AfterSend { get; init; }
        public int Attempts { get; private set; }
        public string? RequestBody { get; private set; }
        public string? ContentType { get; private set; }

        protected override async System.Threading.Tasks.Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Content is not null)
            {
                if (request.Headers.TryGetValues("X-Test", out var values))
                    RequestHeaders = string.Join(",", values);
                if (request.Content.Headers.TryGetValues("X-Body", out var bodyValues))
                    BodyHeaders = string.Join(",", bodyValues);

                RequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
                ContentType = request.Content.Headers.ContentType?.MediaType;
            }

            Attempts++;
            AfterSend?.Invoke();
            return new System.Net.Http.HttpResponseMessage(failFirst && Attempts == 1 ? HttpStatusCode.ServiceUnavailable : statusCode)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }
    }
}
