# VSIX-Based Visual Studio Debugger MCP Plan

## Goal

Build a Visual Studio 2022 debugger wrapper where the C# automation layer is hosted **inside Visual Studio** as a VSIX extension.

The Python MCP server remains the public MCP layer. The VSIX extension exposes a local command channel that the Python MCP server calls.

This replaces the external C# bridge process design.

---

## Architecture

```text
AI Agent / Codex / Claude
  -> Python MCP Server
  -> Local JSON channel
     - named pipe preferred
     - localhost HTTP optional
  -> VSIX Extension loaded inside Visual Studio 2022
  -> Visual Studio SDK / EnvDTE / debugger services
  -> target process under debug
```

Why this design:

- Python stays the MCP-facing layer.
- Visual Studio automation runs inside Visual Studio.
- No external C# bridge EXE is needed.
- The VSIX has direct access to Visual Studio services.
- The extension can later add UI: tool window, status panel, command buttons, logs.

---

## Non-Goals

Do not implement WinDbg/CDB functionality here.

Do not implement raw memory inspection, SOS commands, JIT breakpoints, heap walking, or dump analysis.

Do not build an external C# bridge EXE.

This VSIX path is only for Visual Studio source-level debugging:

```text
source breakpoints
step over / into / out
continue / break
call stack
locals / watches
C# expression evaluation
attach to process
```

---

## VSIX Responsibilities

The VSIX extension should:

- load inside Visual Studio 2022;
- expose a local command server;
- receive JSON debugger commands;
- execute debugger operations through VS SDK / EnvDTE;
- return JSON responses;
- keep Visual Studio responsive;
- log actions and errors;
- enforce basic safety checks if possible.

Recommended internal structure:

```text
VsDebugMcpExtension/
  VsDebugPackage.cs          # AsyncPackage entry point
  CommandServer/
    NamedPipeServer.cs       # preferred local channel
    RequestDispatcher.cs
    ProtocolModels.cs
  Debugging/
    VsDebuggerService.cs
    BreakpointService.cs
    StackService.cs
    EvaluationService.cs
    ProcessAttachService.cs
  Options/
    VsDebugOptions.cs
  Logging/
    ExtensionLogger.cs
```

Use `AsyncPackage` for the VSIX package.

---

## Python MCP Responsibilities

The Python MCP server should:

- expose MCP tools;
- connect to the VSIX local command channel;
- validate tool input;
- apply process allowlist/blocklist;
- apply timeouts;
- restart/reconnect if the VSIX command channel disappears;
- return clean MCP responses to the agent.

The Python side should not call EnvDTE directly.

Suggested structure:

```text
vs-debug-mcp/
  python/
    server.py
    vsix_client.py
    policy.py
    config.json
  vsix/
    VsDebugMcpExtension/
  docs/
    VSIX_DEBUG_MCP_PLAN.md
```

---

## Local Command Channel

Preferred transport:

```text
Named pipe
```

Example pipe name:

```text
\\.\pipe\vs-debug-mcp
```

Alternative:

```text
localhost HTTP server inside VSIX
```

Named pipe is preferred because it is local-only and avoids exposing an HTTP surface.

Use JSON request/response messages.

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

- one request returns one response;
- include request IDs;
- Python MCP owns timeout handling;
- VSIX logs internally;
- avoid writing secrets or large evaluated objects to logs.

---

## Visual Studio API Surface

Use Visual Studio SDK and/or EnvDTE APIs.

Primary APIs:

```text
EnvDTE
EnvDTE80
DTE2
Debugger / Debugger2
Breakpoints
LocalProcesses
Process.Attach()
```

Inside VSIX, acquire services through the package/service provider where possible.

EnvDTE access conceptually:

```csharp
var dte = await GetServiceAsync(typeof(SDTE)) as DTE2;
```

Debugger operations are then performed through:

```text
dte.Debugger
dte.Debugger.Breakpoints
dte.Debugger.LocalProcesses
dte.Debugger.CurrentThread.StackFrames
dte.Debugger.GetExpression(...)
```

Keep UI-thread requirements in mind. Use async package initialization, but marshal to the UI thread when VS APIs require it.

---

## Target MCP Tools

| MCP Tool | Functionality |
|---|---|
| `vs.connect` | Connect Python MCP to VSIX command channel. Return VS version, solution, debugger mode. |
| `vs.get_status` | Return connected state, solution path, debugger mode, breakpoint count, active process if available. |
| `vs.attach_to_process` | Attach VS debugger by process name. |
| `vs.attach_to_pid` | Attach VS debugger by PID. |
| `vs.set_breakpoint` | Set source breakpoint by absolute file path and line. Optional condition. |
| `vs.list_breakpoints` | Return current VS breakpoints. |
| `vs.clear_all_breakpoints` | Delete all breakpoints. |
| `vs.continue_debugging` | Continue execution. |
| `vs.break_all` | Break into debugger. |
| `vs.step_over` | Step over current source line. |
| `vs.step_into` | Step into current call. |
| `vs.step_out` | Step out of current function. |
| `vs.get_current_stack` | Return current call stack in break mode. |
| `vs.evaluate` | Evaluate expression in current frame in break mode. |
| `vs.detach_all` | Detach if possible; do not kill target unless explicitly requested. |

Nice-to-have later:

```text
vs.open_solution(path)
vs.build_solution()
vs.set_function_breakpoint(name)
vs.clear_breakpoint(id)
vs.list_locals()
vs.list_autos()
vs.add_watch(expression)
vs.open_file(path, line)
vs.set_current_frame(index)
vs.attach_to_inventor()
```

`vs.attach_to_inventor()` can call `vs.attach_to_process("Inventor.exe")`.

---

## Example Use Case

General target: any process Visual Studio can debug.

Important example:

```text
Visual Studio 2022
  -> attach to Autodesk Inventor 2023 Professional / Inventor.exe
  -> debug .NET Framework 4.8 add-in source
```

Example agent workflow:

```text
vs.connect()
vs.get_status()
vs.attach_to_process("Inventor.exe")
vs.set_breakpoint("D:\repo\HoleProjectionService.cs", 123)
# user triggers Inventor workflow
vs.get_current_stack()
vs.evaluate("selectedSources.Count")
vs.step_over()
vs.continue_debugging()
vs.clear_all_breakpoints()
```

---

## VSIX Implementation Order

1. Create VSIX project.
2. Add `AsyncPackage`.
3. Confirm extension loads in VS experimental instance.
4. Add minimal status command or log message.
5. Add named pipe server inside VSIX.
6. Add JSON request/response dispatcher.
7. Implement `get_status`.
8. Implement process attach by name/PID.
9. Implement set/list/clear breakpoints.
10. Implement continue/break/step commands.
11. Implement call stack inspection.
12. Implement expression evaluation.
13. Add Python MCP client for the named pipe.
14. Expose MCP tools.
15. Validate first on a toy console app.
16. Validate on Inventor attach workflow.

---

## Safety Guardrails

Default allowlist:

```text
Inventor.exe
DebugToy*.exe
user-configured process names
```

Default blocklist:

```text
chrome.exe
msedge.exe
firefox.exe
1password.exe
bitwarden.exe
KeePass.exe
discord.exe
teams.exe
outlook.exe
lsass.exe
csrss.exe
winlogon.exe
security/EDR/anticheat processes
```

Rules:

- never terminate debuggee unless explicitly requested;
- log attach/detach/breakpoint/step/evaluate operations;
- avoid logging large expression results;
- reject attach requests outside allowlist unless explicitly configured;
- keep named pipe local-only.

---

## Acceptance Criteria

Minimum working version:

- VSIX loads in Visual Studio 2022.
- Python MCP connects to the VSIX local command channel.
- `vs.get_status` returns solution and debugger mode.
- `vs.attach_to_process` attaches VS debugger to a local process.
- `vs.set_breakpoint` sets a source file/line breakpoint.
- `vs.list_breakpoints` and `vs.clear_all_breakpoints` work.
- `vs.continue_debugging` and `vs.break_all` work.
- Step over/into/out work while stopped.
- `vs.get_current_stack` returns call stack in break mode.
- `vs.evaluate` evaluates simple expressions in break mode.
- Cleanup does not kill the debuggee.

---

## Relationship to Existing WinDbg MCP

Use this VSIX debugger wrapper for:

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
