using System;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using VsDebugMcpExtension.Debugging;
using VsDebugMcpExtension.Logging;

namespace VsDebugMcpExtension.CommandServer;

internal sealed class NamedPipeCommandServer : IDisposable
{
    private readonly string _pipeName;
    private readonly RequestDispatcher _dispatcher;
    private readonly ExtensionLogger _logger;
    private readonly CancellationTokenSource _cancellation = new();
    private Task? _serverTask;

    public NamedPipeCommandServer(string pipeName, RequestDispatcher dispatcher, ExtensionLogger logger)
    {
        _pipeName = pipeName;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    public void Start()
    {
        _serverTask = Task.Run(RunAsync);
    }

    public void Dispose()
    {
        _cancellation.Cancel();
        _cancellation.Dispose();
    }

    private async Task RunAsync()
    {
        while (!_cancellation.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous,
                    4096,
                    4096,
                    CreatePipeSecurity());

                await pipe.WaitForConnectionAsync(_cancellation.Token);
                await HandleClientAsync(pipe, _cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.Error("Named pipe server error.", ex);
                await Task.Delay(500, _cancellation.Token);
            }
        }
    }

    private async Task HandleClientAsync(Stream pipe, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(pipe, Encoding.UTF8, false, 4096, leaveOpen: true);
        using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\n"
        };

        string? line = await reader.ReadLineAsync();
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        BridgeResponse response;
        try
        {
            BridgeRequest? request = JsonConvert.DeserializeObject<BridgeRequest>(line);
            if (request is null || string.IsNullOrWhiteSpace(request.Id) || string.IsNullOrWhiteSpace(request.Method))
            {
                response = BridgeResponse.Failure("", "INVALID_REQUEST", "Request must include id and method.");
            }
            else
            {
                object? result = await _dispatcher.DispatchAsync(request.Method, request.Params, cancellationToken);
                response = BridgeResponse.Success(request.Id, result);
            }
        }
        catch (VsDebugCommandException ex)
        {
            response = BridgeResponse.Failure(GetRequestId(line), ex.Code, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.Error("Command failed.", ex);
            response = BridgeResponse.Failure(GetRequestId(line), "UNHANDLED_ERROR", ex.Message);
        }

        await writer.WriteLineAsync(JsonConvert.SerializeObject(
            response,
            new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
    }

    private static string GetRequestId(string line)
    {
        try
        {
            return JsonConvert.DeserializeObject<BridgeRequest>(line)?.Id ?? "";
        }
        catch
        {
            return "";
        }
    }

    private static PipeSecurity CreatePipeSecurity()
    {
        var security = new PipeSecurity();
        var authenticatedUsers = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);
        security.AddAccessRule(new PipeAccessRule(
            authenticatedUsers,
            PipeAccessRights.ReadWrite,
            AccessControlType.Allow));
        return security;
    }
}
