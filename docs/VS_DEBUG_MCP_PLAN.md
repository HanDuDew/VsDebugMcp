# VS Debugger MCP Plan

The compact implementation plan is stored at the repository root in `VS_DEBUGGER_MCP_PYTHON_CSHARP_BRIDGE_COMPACT_PLAN.md`.

This implementation follows the v1 shape from that plan:

- Python owns MCP tools, policy checks, subprocess lifecycle, timeouts, and JSON-line requests.
- C# owns Visual Studio automation through the `VisualStudio.DTE.17.0` running object table entry.
- The bridge writes only JSON responses to stdout and sends diagnostics to stderr.
- Cleanup detaches debugged processes and never kills the target process.

Deferred items:

- Opening or building solutions from MCP.
- Function breakpoints.
- Clearing individual breakpoints by id.
- Locals and watch-window management.
