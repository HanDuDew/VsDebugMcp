using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using EnvDTE;
using EnvDTE80;
using EnvDTE90a;
using Microsoft.VisualStudio.Shell;
using VsDebugMcpExtension.Logging;
using Process = EnvDTE.Process;
using StackFrame = EnvDTE.StackFrame;
using Thread = EnvDTE.Thread;

namespace VsDebugMcpExtension.Debugging;

internal sealed class VsDebuggerService
{
    private readonly AsyncPackage _package;
    private readonly ExtensionLogger _logger;

    public VsDebuggerService(AsyncPackage package, ExtensionLogger logger)
    {
        _package = package;
        _logger = logger;
    }

    public async Task<object> GetStatusAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        return StatusFromDte(dte);
    }

    public async Task<object> AttachToProcessAsync(string processName, CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        string requested = Path.GetFileName(processName);

        foreach (Process process in dte.Debugger.LocalProcesses)
        {
            if (string.Equals(GetProcessName(process), requested, StringComparison.OrdinalIgnoreCase))
            {
                _logger.Info($"Attaching to process {requested} ({process.ProcessID}).");
                process.Attach();
                return ProcessInfo(process, true);
            }
        }

        throw new VsDebugCommandException("PROCESS_NOT_FOUND", $"Local process not found: {processName}");
    }

    public async Task<object> AttachToPidAsync(int pid, CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        foreach (Process process in dte.Debugger.LocalProcesses)
        {
            if (process.ProcessID == pid)
            {
                _logger.Info($"Attaching to PID {pid}.");
                process.Attach();
                return ProcessInfo(process, true);
            }
        }

        throw new VsDebugCommandException("PROCESS_NOT_FOUND", $"Local process not found for PID: {pid}");
    }

    public async Task<object> SetBreakpointAsync(string file, int line, string condition, CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        _logger.Info($"Setting breakpoint {file}:{line}.");
        Breakpoints breakpoints = dte.Debugger.Breakpoints.Add(
            "",
            file,
            line,
            1,
            condition,
            dbgBreakpointConditionType.dbgBreakpointConditionTypeWhenTrue,
            "",
            "",
            0,
            "",
            0,
            dbgHitCountType.dbgHitCountTypeNone);

        foreach (Breakpoint breakpoint in breakpoints)
        {
            return BreakpointInfo(breakpoint, 1);
        }

        throw new VsDebugCommandException("BREAKPOINT_FAILED", "Visual Studio did not return a breakpoint.");
    }

    public async Task<object> ListBreakpointsAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        var results = new List<object>();
        int index = 1;
        foreach (Breakpoint breakpoint in dte.Debugger.Breakpoints)
        {
            results.Add(BreakpointInfo(breakpoint, index));
            index++;
        }

        return new { breakpoints = results, count = results.Count };
    }

    public async Task<object> ClearAllBreakpointsAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        var breakpoints = new List<Breakpoint>();
        foreach (Breakpoint breakpoint in dte.Debugger.Breakpoints)
        {
            breakpoints.Add(breakpoint);
        }

        foreach (Breakpoint breakpoint in breakpoints)
        {
            breakpoint.Delete();
        }

        _logger.Info($"Deleted {breakpoints.Count} breakpoints.");
        return new { deleted = breakpoints.Count };
    }

    public async Task<object> ContinueDebuggingAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        dte.Debugger.Go(false);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    public async Task<object> BreakAllAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        dte.Debugger.Break(true);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    public async Task<object> StepOverAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        dte.Debugger.StepOver(true);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    public async Task<object> StepIntoAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        dte.Debugger.StepInto(true);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    public async Task<object> StepOutAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        dte.Debugger.StepOut(true);
        return new { debugger_mode = GetDebuggerModeName(dte) };
    }

    public async Task<object> GetCurrentStackAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        Thread thread = dte.Debugger.CurrentThread;
        var frames = new List<object>();
        int index = 0;
        foreach (StackFrame frame in thread.StackFrames)
        {
            frames.Add(StackFrameInfo(frame, index));
            index++;
        }

        return new { frames, count = frames.Count };
    }

    public async Task<object> EvaluateAsync(string expression, CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        Expression result = dte.Debugger.GetExpression(expression, true, 10000);
        return new
        {
            expression,
            name = result.Name,
            value = result.Value,
            type = result.Type,
            is_valid = result.IsValidValue
        };
    }

    public async Task<object> DetachAllAsync(CancellationToken cancellationToken)
    {
        DTE2 dte = await GetDteAsync(cancellationToken);
        var processes = new List<Process>();
        foreach (Process process in dte.Debugger.DebuggedProcesses)
        {
            processes.Add(process);
        }

        var detached = new List<object>();
        foreach (Process process in processes)
        {
            detached.Add(ProcessInfo(process, false));
            process.Detach(false);
        }

        _logger.Info($"Detached from {detached.Count} processes.");
        return new { detached, count = detached.Count };
    }

    private async Task<DTE2> GetDteAsync(CancellationToken cancellationToken)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
        var dte = await _package.GetServiceAsync(typeof(DTE)) as DTE2;
        if (dte is null)
        {
            throw new VsDebugCommandException("DTE_UNAVAILABLE", "Visual Studio DTE service is unavailable.");
        }

        return dte;
    }

    private static object StatusFromDte(DTE2 dte)
    {
        string debuggerMode = GetDebuggerModeName(dte);
        object? activeFrame = debuggerMode == "break"
            ? SafeGet(() => StackFrameInfo(dte.Debugger.CurrentStackFrame, 0), null)
            : null;
        object? breakpoint = debuggerMode == "break"
            ? SafeGet(() => MatchingBreakpointInfo(dte), null)
            : null;

        return new
        {
            connected = true,
            version = dte.Version,
            solution = dte.Solution?.FullName ?? "",
            debugger_mode = debuggerMode,
            breakpoint_count = dte.Debugger.Breakpoints.Count,
            active_process = SafeGet(() => ProcessInfo(dte.Debugger.CurrentProcess, true), null),
            active_frame = activeFrame,
            break_reason = activeFrame is null ? null : breakpoint is null ? "break" : "breakpoint",
            breakpoint
        };
    }

    private static object ProcessInfo(Process process, bool attached)
    {
        return new
        {
            id = process.ProcessID,
            name = GetProcessName(process),
            full_name = process.Name,
            attached
        };
    }

    private static object BreakpointInfo(Breakpoint breakpoint, int index)
    {
        return new
        {
            id = breakpoint.Name,
            index,
            file = breakpoint.File,
            function = breakpoint.FunctionName,
            line = breakpoint.FileLine,
            enabled = breakpoint.Enabled,
            condition = breakpoint.Condition
        };
    }

    private static object StackFrameInfo(StackFrame frame, int index)
    {
        StackFrame2? frame2 = frame as StackFrame2;
        return new
        {
            index,
            depth = SafeGet(() => frame2?.Depth, null),
            function = frame.FunctionName,
            file = SafeGet(() => frame2?.FileName, "") ?? "",
            line = SafeGet(() => frame2 is null ? 0 : checked((int)frame2.LineNumber), 0),
            language = frame.Language,
            module = frame.Module,
            return_type = frame.ReturnType,
            user_code = SafeGet(() => frame2?.UserCode, null)
        };
    }

    private static object? MatchingBreakpointInfo(DTE2 dte)
    {
        StackFrame2? frame = dte.Debugger.CurrentStackFrame as StackFrame2;
        if (frame is null)
        {
            return null;
        }

        string activeFile = NormalizePath(SafeGet(() => frame.FileName, "") ?? "");
        int activeLine = SafeGet(() => checked((int)frame.LineNumber), 0);
        if (string.IsNullOrWhiteSpace(activeFile) || activeLine <= 0)
        {
            return null;
        }

        int index = 1;
        foreach (Breakpoint breakpoint in dte.Debugger.Breakpoints)
        {
            string breakpointFile = NormalizePath(SafeGet(() => breakpoint.File, "") ?? "");
            if (breakpoint.Enabled
                && breakpoint.FileLine == activeLine
                && string.Equals(breakpointFile, activeFile, StringComparison.OrdinalIgnoreCase))
            {
                return BreakpointInfo(breakpoint, index);
            }

            index++;
        }

        return null;
    }

    private static string GetProcessName(Process process) => Path.GetFileName(process.Name);

    private static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "";
        }

        try
        {
            return Path.GetFullPath(path);
        }
        catch
        {
            return path;
        }
    }

    private static string GetDebuggerModeName(DTE2 dte)
    {
        return dte.Debugger.CurrentMode switch
        {
            dbgDebugMode.dbgDesignMode => "design",
            dbgDebugMode.dbgBreakMode => "break",
            dbgDebugMode.dbgRunMode => "run",
            _ => $"unknown:{dte.Debugger.CurrentMode}"
        };
    }

    private static T? SafeGet<T>(Func<T> getter, T? fallback)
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

    private static object? GetComProperty(object target, string propertyName, object? fallback)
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
            return fallback;
        }
    }
}
