using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace VsDebugMcpExtension.CommandServer;

internal sealed class BridgeRequest
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("method")]
    public string Method { get; set; } = "";

    [JsonProperty("params")]
    public JObject Params { get; set; } = new();
}

internal sealed class BridgeResponse
{
    [JsonProperty("id")]
    public string Id { get; set; } = "";

    [JsonProperty("ok")]
    public bool Ok { get; set; }

    [JsonProperty("result")]
    public object? Result { get; set; }

    [JsonProperty("error")]
    public BridgeError? Error { get; set; }

    public static BridgeResponse Success(string id, object? result) =>
        new() { Id = id, Ok = true, Result = result };

    public static BridgeResponse Failure(string id, string code, string message) =>
        new() { Id = id, Ok = false, Error = new BridgeError(code, message) };
}

internal sealed class BridgeError
{
    public BridgeError(string code, string message)
    {
        Code = code;
        Message = message;
    }

    [JsonProperty("code")]
    public string Code { get; }

    [JsonProperty("message")]
    public string Message { get; }
}
