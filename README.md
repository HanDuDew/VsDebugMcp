# VS Debugger MCP

MCP server for driving normal Visual Studio 2022 source debugging from an AI agent.

Architecture:

```text
MCP client -> Python MCP server -> named pipe -> VSIX loaded inside Visual Studio 2022 -> EnvDTE
```

This project is intentionally separate from WinDbg/CDB debugging. Use it for source breakpoints, source stepping, call stacks, and expression evaluation in Visual Studio.

## Requirements

- Windows
- Visual Studio 2022 already running with the solution open
- Same privilege level for the bridge and Visual Studio
- Visual Studio extension workload / VSSDK build tools for building the VSIX
- Python 3.10+
- `uv` or another Python runner

## Build

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" vsix\VsDebugMcpExtension\VsDebugMcpExtension.csproj /restore /t:Build /p:Configuration=Debug
uv sync
```

The VSIX is emitted to `vsix\VsDebugMcpExtension\bin\Debug\VsDebugMcpExtension.vsix` when built with Visual Studio MSBuild.

## Run

```powershell
uv run vs-debugger
```

MCP config example:

```json
{
  "mcpServers": {
    "vs-debugger": {
      "command": "uv",
      "args": ["run", "vs-debugger"],
      "cwd": "Path\\To\\VS-Debugger-mcp"
    }
  }
}
```

The VSIX exposes `\\.\pipe\vs-debug-mcp`. Configure a different pipe name in `python\vs_debugger_mcp\config.json` if needed.

## Tools

- `vs.connect`
- `vs.get_status`
- `vs.attach_to_process`
- `vs.attach_to_pid`
- `vs.set_breakpoint`
- `vs.list_breakpoints`
- `vs.clear_all_breakpoints`
- `vs.continue_debugging`
- `vs.break_all`
- `vs.step_over`
- `vs.step_into`
- `vs.step_out`
- `vs.get_current_stack`
- `vs.evaluate`
- `vs.detach_all`
