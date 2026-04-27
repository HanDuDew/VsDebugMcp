# VS Debugger MCP

MCP server for driving Visual Studio 2022 source debugging from an AI agent.

This project allows an AI agent to connect to a running Visual Studio instance, attach to processes, set breakpoints, step through code, and evaluate expressions using the Visual Studio SDK and EnvDTE.

## Architecture

```text
AI Agent -> Python MCP Server (FastMCP) -> Named Pipe -> VSIX Extension (inside VS 2022) -> EnvDTE
```

- **Python MCP Server**: Exposes the toolset to the AI agent.
- **VSIX Extension**: Hosts a named pipe server inside Visual Studio to execute debugger commands.
- **Named Pipe**: Default address is `\\.\pipe\vs-debug-mcp`.

## Requirements

- Windows
- Visual Studio 2022 (with "Visual Studio extension development" workload)
- Python 3.10+
- `uv` (recommended)

## Installation & Setup

### 🚀 Quick Start (Recommended)
If you don't want to build the extension yourself:
1. Download the latest `.vsix` file from the [Releases](https://github.com/HanDuDew/VsDebugMcp/releases) page on GitHub.
2. Double-click the `.vsix` file to install it into Visual Studio 2022.
3. Skip to [Step 2: Python Setup](#2-python-setup).

---

### Building from Source
Follow these steps if you want to modify the extension or build it yourself.

### 0. Prerequisites: Visual Studio SDK
To build the VSIX extension, you must have the **Visual Studio extension development** workload installed.
1. Open the **Visual Studio Installer**.
2. Click **Modify** on your Visual Studio 2022 installation.
3. In the **Workloads** tab, find the **Other Toolsets** section and check **Visual Studio extension development**.
4. Click **Modify** to download and install the required library.

### 1. Build and Install VSIX
Build the extension and install the resulting `.vsix` file, or run it in the Experimental Instance.

```powershell
# Build using MSBuild (path may vary based on VS edition)
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" vsix\VsDebugMcpExtension\VsDebugMcpExtension.csproj /restore /t:Build /p:Configuration=Debug
```

The VSIX is located at: `vsix\VsDebugMcpExtension\bin\Debug\VsDebugMcpExtension.vsix`

### 2. Python Setup
```powershell
uv sync
```

## Running

1. Open Visual Studio 2022 and your solution.
2. Ensure the **VS Debug MCP** extension is running (it starts automatically with the IDE).
3. Start the MCP server:
```powershell
uv run vs-debugger
```

### MCP Configuration
Example for Claude Desktop or other MCP clients:
**Please change the `cwd` to the root directory of this project on your local machine.**

```json
{
  "mcpServers": {
    "vs-debugger": {
      "command": "uv",
      "args": ["run", "vs-debugger"],
      "cwd": "C:\\Path\\To\\VS-Debugger-mcp"
    }
  }
}
```

## Tools

| Tool | Description |
|---|---|
| `vs.connect` | Connects to the VSIX command server. |
| `vs.get_status` | Gets current VS state (solution, mode, active process). |
| `vs.attach_to_process` | Attaches to a process by name. |
| `vs.attach_to_pid` | Attaches to a process by PID. |
| `vs.set_breakpoint` | Sets a source breakpoint (file/line). |
| `vs.list_breakpoints` | Lists all current breakpoints. |
| `vs.clear_all_breakpoints` | Removes all breakpoints. |
| `vs.continue_debugging` | Continues execution (Go). |
| `vs.break_all` | Pauses execution (Break All). |
| `vs.step_over` / `into` / `out` | Stepping commands. |
| `vs.get_current_stack` | Retrieves the call stack of the current thread. |
| `vs.evaluate` | Evaluates a C# expression in the current context. |
| `vs.detach_all` | Detaches from all debugged processes. |

## Protocol & Design Rationale

The current implementation uses a **one-connection-per-command** model. 

### Why this choice for v1:
- **Low Risk**: Avoids complex connection lifecycle management inside the Visual Studio process.
- **Robustness**: If the Python client crashes or a tool call is cancelled, the pipe server naturally resets for the next command.
- **Simplicity**: Maps cleanly to independent MCP tool calls. No need to manage concurrent requests, partial disconnects, or keepalives.

### Tradeoffs:
- **Overhead**: Every tool call pays the cost of a pipe connect/disconnect.
- **State**: No persistent session state or event streaming (e.g., "breakpoint hit" notifications).

Given that MCP tool calls are relatively low-frequency, the overhead is negligible compared to the latency of Visual Studio debugger operations.

## Security & Limitations

- **Pipe Access Control**: Currently, the named pipe is accessible to all authenticated users on the local machine. **Future improvement**: Restrict access to the current user's SID only.
- **Process Filtering**: `python/vs_debugger_mcp/config.json` allows configuring allowlists/blocklists to prevent unauthorized debugging of sensitive processes.
- **Shutdown**: The background command server task is cancelled but not fully awaited during Visual Studio shutdown, which may occasionally result in "ObjectDisposedException" in internal logs.

## Future Directions

- **Persistent Sessions (Protocol v2)**: Upgrade the pipe server to handle multiple requests over a single connection using a command loop.
- **Remote Communication**: Support for HTTP or WebSockets to allow the Python MCP server to communicate with Visual Studio across different machines (e.g., if the agent is running in a cloud environment).
- **Event Streaming**: Implement push notifications for debugger events like `on_break` or `on_exception`.
- **UI Integration**: Add a Visual Studio tool window for monitoring MCP server status and logs.
- **Advanced Inspection**: Add support for listing locals, watches, and autos.

## Project Structure

- `vsix/`: Visual Studio extension source code (Main working implementation).
- `python/`: Python MCP server implementation.
- `csharp/`: **Experimental/Unused**. This contains a standalone bridge implementation that is not currently functional. We welcome contributions from anyone who can help make this standalone executable approach work as an alternative to the VSIX.
- `docs/plans/`: Historical implementation plans (ignored by git).

## Special Thanks

Special thanks to **OpenAI Codex / GPT5.5** and **Google Gemini** for their extensive assistance in the architectural design, implementation, and documentation of this project.

## Contributing

Community edits, forks, and pull requests are welcomed! This project aims to provide the best possible interface for AI agents to interact with Visual Studio.

1. Fork the repository.
2. Create a feature branch.
3. Submit a PR with clear documentation of your changes.
