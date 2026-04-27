using System.Collections;
using System.Diagnostics;
using System.Text.Json;

namespace VsDebugBridge;

internal sealed class BridgeCommandException : Exception
{
    public string Code { get; }

    public BridgeCommandException(string code, string message) : base(message)
    {
        Code = code;
    }
}

internal sealed class VsDebugService
{
    private readonly DteConnector _connector;

    public VsDebugService(DteConnector connector)
    {
        _connector = connector;
    }

    public object? Handle(string method, JsonElement parameters)
    {
        return method switch
        {
            "connect" => Connect(),
            "get_status" => GetStatus(),
            "attach_to_process" => AttachToProcess(GetString(parameters, "process_name")),
            "attach_to_pid" => AttachToPid(GetInt(parameters, "pid")),
            "set_breakpoint" => SetBreakpoint(
                GetString(parameters, "file"),
                GetInt(parameters, "line"),
                GetOptionalString(parameters, "condition") ?? ""),
            "list_breakpoints" => ListBreakpoints(),
            "clear_all_breakpoints" => ClearAllBreakpoints(),
            "continue_debugging" => ContinueDebugging(),
            "break_all" => BreakAll(),
            "step_over" => StepOver(),
            "step_into" => StepInto(),
            "step_out" => StepOut(),
            "get_current_stack" => GetCurrentStack(),
            "evaluate" => Evaluate(GetString(parameters, "expression")),
            "detach_all" => DetachAll(),
            _ => throw new BridgeCommandException("UNKNOWN_METHOD", $"Unknown method: {method}")
        };
    }

    private object Connect()
    {
        dynamic dte = _connector.Connect();
        return StatusFromDte(dte);
    }

    private object GetStatus()
    {
        dynamic dte = _connector.Dte;
        return StatusFromDte(dte);
    }

    private object AttachToProcess(string processName)
    {
        dynamic dte = _connector.Dte;
        string requested = Path.GetFileName(processName);
        foreach (dynamic process in dte.Debugger.LocalProcesses)
        {
            string name = GetProcessName(process);
            if (string.Equals(name, requested, StringComparison.OrdinalIgnoreCase))
            {
                process.Attach();
                return ProcessInfo(process, attached: true);
            }
        }

        throw new BridgeCommandException("PROCESS_NOT_FOUND", $"Local process not found: {processName}");
    }

    private object AttachToPid(int pid)
    {
        dynamic dte = _connector.Dte;
        foreach (dynamic process in dte.Debugger.LocalProcesses)
        {
            int processId = Convert.ToInt32(GetProperty(process, "ProcessID", 0));
            if (processId == pid)
            {
                process.Attach();
                return ProcessInfo(process, attached: true);
            }
        }

        throw new BridgeCommandException("PROCESS_NOT_FOUND", $"Local process not found for PID: {pid}");
    }

    private object SetBreakpoint(string file, int line, string condition)
    {
        dynamic dte = _connector.Dte;
        dynamic breakpoints = dte.Debugger.Breakpoints.Add(
            "",
            file,
            line,
            1,
            condition,
            1,
            "",
            0,
            "",
            0,
            1);

        dynamic breakpoint = FirstItem(breakpoints)
            ?? throw new BridgeCommandException("BREAKPOINT_FAILED", "Visual Studio did not return a breakpoint.");

        return BreakpointInfo(breakpoint, 1);
    }

    private object ListBreakpoints()
    {
        dynamic dte = _connector.Dte;
        var results = new List<object>();
        int index = 1;
        foreach (dynamic breakpoint in dte.Debugger.Breakpoints)
        {
            results.Add(BreakpointInfo(breakpoint, index));
            index++;
        }

        return new { breakpoints = results, count = results.Count };
    }

    private object ClearAllBreakpoints()
    {
        dynamic dte = _connector.Dte;
        var breakpoints = new List<dynamic>();
        foreach (dynamic breakpoint in dte.Debugger.Breakpoints)
        {
            breakpoints.Add(breakpoint);
        }

        foreach (dynamic breakpoint in breakpoints)
        {
            breakpoint.Delete();
        }

        return new { deleted = breakpoints.Count };
    }

    private object ContinueDebugging()
    {
        dynamic dte = _connector.Dte;
        dte.Debugger.Go(false);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    private object BreakAll()
    {
        dynamic dte = _connector.Dte;
        dte.Debugger.Break(true);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    private object StepOver()
    {
        dynamic dte = _connector.Dte;
        dte.Debugger.StepOver(true);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    private object StepInto()
    {
        dynamic dte = _connector.Dte;
        dte.Debugger.StepInto(true);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    private object StepOut()
    {
        dynamic dte = _connector.Dte;
        dte.Debugger.StepOut(true);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    private object GetCurrentStack()
    {
        dynamic dte = _connector.Dte;
        var frames = new List<object>();
        int index = 0;
        foreach (dynamic frame in dte.Debugger.CurrentThread.StackFrames)
        {
            frames.Add(new
            {
                index,
                function = GetProperty(frame, "FunctionName", ""),
                file = GetProperty(frame, "FileName", ""),
                line = GetProperty(frame, "LineNumber", 0),
                language = GetProperty(frame, "Language", "")
            });
            index++;
        }

        return new { frames, count = frames.Count };
    }

    private object Evaluate(string expression)
    {
        dynamic dte = _connector.Dte;
        dynamic result = dte.Debugger.GetExpression(expression, true, 10000);
        return new
        {
            expression,
            name = GetProperty(result, "Name", expression),
            value = GetProperty(result, "Value", ""),
            type = GetProperty(result, "Type", ""),
            is_valid = Convert.ToBoolean(GetProperty(result, "IsValidValue", false))
        };
    }

    private object DetachAll()
    {
        dynamic dte = _connector.Dte;
        var processes = new List<dynamic>();
        foreach (dynamic process in dte.Debugger.DebuggedProcesses)
        {
            processes.Add(process);
        }

        var detached = new List<object>();
        foreach (dynamic process in processes)
        {
            detached.Add(ProcessInfo(process, attached: false));
            process.Detach(false);
        }

        return new { detached, count = detached.Count };
    }

    private static object StatusFromDte(dynamic dte)
    {
        return new
        {
            connected = true,
            version = SafeGet(() => (string)dte.Version, ""),
            solution = SafeGet(() => (string)dte.Solution.FullName, ""),
            debugger_mode = GetDebuggerModeName(dte),
            breakpoint_count = SafeGet(() => (int)dte.Debugger.Breakpoints.Count, 0),
            active_process = SafeGet(() => ProcessInfo(dte.Debugger.CurrentProcess, attached: true), null)
        };
    }

    private static object ProcessInfo(dynamic process, bool attached)
    {
        return new
        {
            id = GetProperty(process, "ProcessID", 0),
            name = GetProcessName(process),
            full_name = GetProperty(process, "Name", ""),
            attached
        };
    }

    private static object BreakpointInfo(dynamic breakpoint, int index)
    {
        return new
        {
            id = GetProperty(breakpoint, "Name", index.ToString()),
            index,
            file = GetProperty(breakpoint, "File", ""),
            function = GetProperty(breakpoint, "FunctionName", ""),
            line = GetProperty(breakpoint, "FileLine", 0),
            enabled = GetProperty(breakpoint, "Enabled", false),
            condition = GetProperty(breakpoint, "Condition", "")
        };
    }

    private static string GetProcessName(dynamic process)
    {
        string fullName = Convert.ToString(GetProperty(process, "Name", "")) ?? "";
        return Path.GetFileName(fullName);
    }

    private static string GetDebuggerModeName(dynamic dte)
    {
        int mode = SafeGet(() => (int)dte.Debugger.CurrentMode, -1);
        return mode switch
        {
            1 => "design",
            2 => "break",
            3 => "run",
            _ => $"unknown:{mode}"
        };
    }

    private static dynamic? FirstItem(dynamic collection)
    {
        if (collection is IEnumerable enumerable)
        {
            foreach (object item in enumerable)
            {
                return item;
            }
        }

        return null;
    }

    private static object? GetProperty(dynamic target, string propertyName, object? fallback)
    {
        try
        {
            return target.GetType().InvokeMember(
                propertyName,
                System.Reflection.BindingFlags.GetProperty,
                null,
                target,
                null);
        }
        catch
        {
            try
            {
                return ((object)target).GetType().GetProperty(propertyName)?.GetValue(target) ?? fallback;
            }
            catch
            {
                return fallback;
            }
        }
    }

    private static T SafeGet<T>(Func<T> getter, T fallback)
    {
        try
        {
            return getter();
        }
        catch
        {
            return fallback;
        }
    }

    private static string GetString(JsonElement parameters, string name)
    {
        if (parameters.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString() ?? "";
        }

        throw new BridgeCommandException("INVALID_PARAMS", $"Missing string parameter: {name}");
    }

    private static string? GetOptionalString(JsonElement parameters, string name)
    {
        if (parameters.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString();
        }

        return null;
    }

    private static int GetInt(JsonElement parameters, string name)
    {
        if (parameters.TryGetProperty(name, out JsonElement value) && value.TryGetInt32(out int result))
        {
            return result;
        }

        throw new BridgeCommandException("INVALID_PARAMS", $"Missing integer parameter: {name}");
    }
}
