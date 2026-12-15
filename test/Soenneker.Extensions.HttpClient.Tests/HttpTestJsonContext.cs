using System.Text.Json.Serialization;

namespace Soenneker.Extensions.HttpClient.Tests;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(JsonCompatibilityTests.Payload))]
internal partial class HttpTestJsonContext : JsonSerializerContext
{
}
