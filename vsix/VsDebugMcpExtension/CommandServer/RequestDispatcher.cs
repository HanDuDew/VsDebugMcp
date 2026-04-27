using System;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using VsDebugMcpExtension.Debugging;
using VsDebugMcpExtension.Logging;

namespace VsDebugMcpExtension.CommandServer;

internal sealed class RequestDispatcher
{
    private readonly VsDebuggerService _debuggerService;
    private readonly ExtensionLogger _logger;

    public RequestDispatcher(VsDebuggerService debuggerService, ExtensionLogger logger)
    {
        _debuggerService = debuggerService;
        _logger = logger;
    }

    public async Task<object?> DispatchAsync(string method, JObject parameters, CancellationToken cancellationToken)
    {
        _logger.Info($"Command: {method}");

        return method switch
        {
            "connect" => await _debuggerService.GetStatusAsync(cancellationToken),
            "get_status" => await _debuggerService.GetStatusAsync(cancellationToken),
            "attach_to_process" => await _debuggerService.AttachToProcessAsync(RequiredString(parameters, "process_name"), cancellationToken),
            "attach_to_pid" => await _debuggerService.AttachToPidAsync(RequiredInt(parameters, "pid"), cancellationToken),
            "set_breakpoint" => await _debuggerService.SetBreakpointAsync(
                RequiredString(parameters, "file"),
                RequiredInt(parameters, "line"),
                OptionalString(parameters, "condition") ?? "",
                cancellationToken),
            "list_breakpoints" => await _debuggerService.ListBreakpointsAsync(cancellationToken),
            "clear_all_breakpoints" => await _debuggerService.ClearAllBreakpointsAsync(cancellationToken),
            "continue_debugging" => await _debuggerService.ContinueDebuggingAsync(cancellationToken),
            "break_all" => await _debuggerService.BreakAllAsync(cancellationToken),
            "step_over" => await _debuggerService.StepOverAsync(cancellationToken),
            "step_into" => await _debuggerService.StepIntoAsync(cancellationToken),
            "step_out" => await _debuggerService.StepOutAsync(cancellationToken),
            "get_current_stack" => await _debuggerService.GetCurrentStackAsync(cancellationToken),
            "evaluate" => await _debuggerService.EvaluateAsync(RequiredString(parameters, "expression"), cancellationToken),
            "detach_all" => await _debuggerService.DetachAllAsync(cancellationToken),
            _ => throw new VsDebugCommandException("UNKNOWN_METHOD", $"Unknown method: {method}")
        };
    }

    private static string RequiredString(JObject parameters, string name)
    {
        string? value = parameters.Value<string>(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new VsDebugCommandException("INVALID_PARAMS", $"Missing string parameter: {name}");
        }

        return value!;
    }

    private static string? OptionalString(JObject parameters, string name) =>
        parameters.Value<string>(name);

    private static int RequiredInt(JObject parameters, string name)
    {
        JToken? value = parameters[name];
        if (value is null || value.Type != JTokenType.Integer)
        {
            throw new VsDebugCommandException("INVALID_PARAMS", $"Missing integer parameter: {name}");
        }

        return value.Value<int>();
    }
}
