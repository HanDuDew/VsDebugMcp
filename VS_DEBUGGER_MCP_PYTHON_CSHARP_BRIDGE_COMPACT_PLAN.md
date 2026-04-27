# VS Debugger MCP Wrapper — Compact Implementation Plan

## Goal

Build a Visual Studio 2022 source-debugger wrapper for AI agents.

This wrapper should let an MCP client drive normal Visual Studio debugging: connect to VS, attach to a process, set source breakpoints, continue/break/step, inspect stack frames, and evaluate expressions.

Do **not** include WinDbg/CDB logic here. The existing WinDbg MCP already handles SOS, JIT breakpoints, heap/object inspection, and runtime forensics.

## Architecture

Use a Python MCP server plus a C# Visual Studio automation bridge.

```text
AI Agent / Codex
  -> Python MCP Server
  -> JSON over stdio or named pipe
  -> C# VS Automation Bridge
  -> EnvDTE / EnvDTE80 / VS SDK
  -> Visual Studio 2022
  -> target process
```

Why:

- Python is the mature MCP/tooling layer.
- C# is the correct layer for EnvDTE, COM interop, and STA threading.
- The C# bridge should not implement MCP. It only accepts JSON commands and returns JSON results.

## VS SDK / EnvDTE

Visual Studio has automation APIs, not simple debugger HTTP endpoints.

Use:

```text
EnvDTE
EnvDTE80
DTE2
Debugger / Debugger2
Breakpoints
LocalProcesses
Process.Attach()
```

Visual Studio 2022 ProgID:

```text
VisualStudio.DTE.17.0
```

C# bridge connection:

```csharp
object obj = Marshal.GetActiveObject("VisualStudio.DTE.17.0");
DTE2 dte = (DTE2)obj;
```

C# bridge requirements:

- Windows only.
- `[STAThread]`.
- Same privilege level as Visual Studio.
- Touch EnvDTE only from the STA thread.
- V1 assumes user manually opens Visual Studio and solution first.

## Example Use Case

General target: any process Visual Studio can debug.

Important example:

```text
VS 2022 -> attach to Inventor.exe -> debug .NET Framework 4.8 add-in source
```

Example agent flow:

```text
vs.connect()
vs.get_status()
vs.attach_to_process("Inventor.exe")
vs.set_breakpoint("D:\repo\HoleProjectionService.cs", 123)
vs.get_current_stack()
vs.evaluate("selectedSources.Count")
vs.step_over()
vs.continue_debugging()
vs.clear_all_breakpoints()
```

## Suggested Structure

```text
vs-debug-mcp/
  python/
    server.py
    bridge_client.py
    policy.py
    config.json

  csharp/
    VsDebugBridge/
      Program.cs
      DteConnector.cs
      VsDebugService.cs
      Models.cs
      VsDebugBridge.csproj

  docs/
    VS_DEBUG_MCP_PLAN.md
```

## Bridge Protocol

Use JSON lines.

Request:

```json
{"id":"1","method":"set_breakpoint","params":{"file":"D:\\repo\\File.cs","line":123,"condition":""}}
```

Success:

```json
{"id":"1","ok":true,"result":{"breakpoint_id":"1","file":"D:\\repo\\File.cs","line":123}}
```

Error:

```json
{"id":"1","ok":false,"error":{"code":"BREAKPOINT_FAILED","message":"Visual Studio could not bind breakpoint."}}
```

Rules:

- stdout from C# bridge must be JSON only.
- logs go to stderr or a file.
- one request line returns one response line.
- Python adds timeouts and restarts bridge if needed.

## Target MCP Tools

| Tool | Functionality |
|---|---|
| `vs.connect` | Connect to running VS 2022 through the bridge. Return VS version, solution path, debugger mode. |
| `vs.get_status` | Return connected state, solution, debugger mode, breakpoint count, active process if available. |
| `vs.attach_to_process` | Attach VS debugger by process name using `Debugger.LocalProcesses` and `Process.Attach()`. |
| `vs.attach_to_pid` | Attach VS debugger by PID. Useful when multiple processes share a name. |
| `vs.set_breakpoint` | Set source breakpoint by absolute file path and line. Optional condition. |
| `vs.list_breakpoints` | Return current breakpoints: id/index, file/function, line, enabled state, condition. |
| `vs.clear_all_breakpoints` | Delete all breakpoints. |
| `vs.continue_debugging` | Continue execution with `dte.Debugger.Go()`. |
| `vs.break_all` | Break into debugger with `dte.Debugger.Break()`. |
| `vs.step_over` | Step over with `dte.Debugger.StepOver()`. |
| `vs.step_into` | Step into with `dte.Debugger.StepInto()`. |
| `vs.step_out` | Step out with `dte.Debugger.StepOut()`. |
| `vs.get_current_stack` | Return current call stack in break mode using `CurrentThread.StackFrames`. |
| `vs.evaluate` | Evaluate expression in break mode using `Debugger.GetExpression(...)`. |
| `vs.detach_all` | Detach if possible. Never kill target unless explicitly requested. |

Nice-to-have later:

```text
vs.open_solution(path)
vs.build_solution()
vs.set_function_breakpoint(name)
vs.clear_breakpoint(id)
vs.list_locals()
vs.add_watch(expression)
vs.open_file(path, line)
vs.set_current_frame(index)
vs.attach_to_inventor()
```

`vs.attach_to_inventor()` can just call `vs.attach_to_process("Inventor.exe")`.

## Python MCP Responsibilities

- Expose MCP tools.
- Start/restart C# bridge.
- Send JSON commands to bridge.
- Read JSON responses from bridge.
- Enforce process allowlist/blocklist.
- Validate breakpoint file paths.
- Add timeouts.
- Return clean MCP results.

Python should not call EnvDTE directly.

## C# Bridge Responsibilities

- Run as `[STAThread]`.
- Connect to `VisualStudio.DTE.17.0`.
- Hold active `DTE2`.
- Execute EnvDTE debugger operations.
- Return JSON responses.
- Keep stdout JSON-only.
- Write logs to stderr/file.
- Process one command at a time.

Avoid async/threading in v1.

## Implementation Order

1. C# DTE probe: connect to running VS and print version, solution, debugger mode.
2. C# JSON bridge: add command loop with `connect` and `get_status`.
3. Python bridge client: start bridge and call `connect` / `get_status`.
4. Python MCP tools: expose `vs.connect` / `vs.get_status`.
5. Attach + breakpoints: implement attach by name/PID and set/list/clear breakpoints.
6. Execution control: continue, break all, step over/into/out.
7. Inspection: call stack and expression evaluation.
8. Validate on simple console app, then Inventor attach workflow.

## Acceptance Criteria

Minimum version should:

- connect to running Visual Studio 2022;
- report solution and debugger mode;
- attach to process by name/PID;
- set source file/line breakpoint;
- list and clear breakpoints;
- continue and break execution;
- step over/into/out;
- return current call stack in break mode;
- evaluate simple expressions in break mode;
- avoid killing debuggee during cleanup.

Expected MCP config shape:

```json
{
  "mcpServers": {
    "vs-debugger": {
      "command": "uv",
      "args": ["run", "vs-debugger"],
      "cwd": "path\\to\\project root"
    }
  }
}
```

## Relationship to Existing WinDbg MCP

Use VS wrapper for:

```text
source breakpoints
source stepping
locals/watches
C# expression evaluation
normal developer debugging
```

Use existing WinDbg/CDB MCP for:

```text
Inventor freezes
SOS / CLR diagnostics
JIT-level managed breakpoints
managed heap/object inspection
all-thread stack dumps
runtime forensics
```

They are complementary.
