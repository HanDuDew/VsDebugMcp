# VSIX Debug MCP Plan

The detailed VSIX plan is stored at the repository root in `VSIX_VISUAL_STUDIO_DEBUGGER_MCP_PLAN.md`.

Current implementation:

- Python MCP tools connect to a local named pipe: `\\.\pipe\vs-debug-mcp`.
- The VSIX extension hosts the pipe server inside Visual Studio.
- Debugger operations run through `DTE2` acquired from Visual Studio's service provider.
- The legacy external C# bridge remains in `csharp/VsDebugBridge` for comparison, but it is no longer the default MCP transport.

Build the extension from:

```powershell
& "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe" vsix\VsDebugMcpExtension\VsDebugMcpExtension.csproj /restore /t:Build /p:Configuration=Debug
```

The generated VSIX is written to `vsix\VsDebugMcpExtension\bin\Debug\VsDebugMcpExtension.vsix`.
Then install or debug it in Visual Studio 2022. Once loaded, run the Python MCP server:

```powershell
uv run vs-debugger
```
