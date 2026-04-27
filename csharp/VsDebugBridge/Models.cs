using System.Text.Json;
using System.Text.Json.Serialization;

namespace VsDebugBridge;

internal sealed class BridgeRequest
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("method")]
    public string Method { get; set; } = "";

    [JsonPropertyName("params")]
    public JsonElement Params { get; set; }
}

internal sealed class BridgeResponse
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("ok")]
    public bool Ok { get; set; }

    [JsonPropertyName("result")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public object? Result { get; set; }

    [JsonPropertyName("error")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public BridgeError? Error { get; set; }

    public static BridgeResponse Success(string id, object? result) =>
        new() { Id = id, Ok = true, Result = result };

    public static BridgeResponse Failure(string id, string code, string message) =>
        new() { Id = id, Ok = false, Error = new BridgeError(code, message) };
}

internal sealed record BridgeError(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message);
