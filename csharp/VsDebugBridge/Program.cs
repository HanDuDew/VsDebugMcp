using System.Text.Json;
using VsDebugBridge;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [STAThread]
    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.InputEncoding = System.Text.Encoding.UTF8;

        var service = new VsDebugService(new DteConnector());
        string? line;
        while ((line = Console.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            BridgeResponse response;
            try
            {
                BridgeRequest? request = JsonSerializer.Deserialize<BridgeRequest>(line, JsonOptions);
                if (request is null || string.IsNullOrWhiteSpace(request.Id) || string.IsNullOrWhiteSpace(request.Method))
                {
                    response = BridgeResponse.Failure("", "INVALID_REQUEST", "Request must include id and method.");
                }
                else
                {
                    object? result = service.Handle(request.Method, request.Params);
                    response = BridgeResponse.Success(request.Id, result);
                }
            }
            catch (BridgeCommandException ex)
            {
                response = BridgeResponse.Failure(GetRequestId(line), ex.Code, ex.Message);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                response = BridgeResponse.Failure(GetRequestId(line), "UNHANDLED_ERROR", ex.Message);
            }

            Console.WriteLine(JsonSerializer.Serialize(response, JsonOptions));
            Console.Out.Flush();
        }

        return 0;
    }

    private static string GetRequestId(string line)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(line);
            if (document.RootElement.TryGetProperty("id", out JsonElement id) && id.ValueKind == JsonValueKind.String)
            {
                return id.GetString() ?? "";
            }
        }
        catch
        {
        }

        return "";
    }
}
