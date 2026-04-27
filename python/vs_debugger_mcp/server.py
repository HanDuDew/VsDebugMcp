from __future__ import annotations

from typing import Any

from mcp.server.fastmcp import FastMCP

from .config import load_config
from .policy import (
    PolicyError,
    validate_breakpoint_file,
    validate_line,
    validate_pid,
    validate_process_name,
)
from .vsix_client import VsixClient, VsixClientError

CONFIG = load_config()
VSIX = VsixClient(
    pipe_name=CONFIG.bridge.pipe_name,
    timeout_seconds=CONFIG.bridge.request_timeout_seconds,
)
mcp = FastMCP("vs-debugger")


def _bridge_call(method: str, params: dict[str, Any] | None = None) -> Any:
    try:
        return VSIX.request(method, params)
    except (VsixClientError, PolicyError) as exc:
        raise RuntimeError(str(exc)) from exc


@mcp.tool(name="vs.connect")
def connect() -> Any:
    """Connect to a running Visual Studio 2022 instance."""
    return _bridge_call("connect")


@mcp.tool(name="vs.get_status")
def get_status() -> Any:
    """Return Visual Studio solution, debugger mode, active process, and breakpoint count."""
    return _bridge_call("get_status")


@mcp.tool(name="vs.attach_to_process")
def attach_to_process(process_name: str) -> Any:
    """Attach Visual Studio debugger to the first local process with this executable name."""
    safe_name = validate_process_name(process_name, CONFIG.policy)
    return _bridge_call("attach_to_process", {"process_name": safe_name})


@mcp.tool(name="vs.attach_to_pid")
def attach_to_pid(pid: int) -> Any:
    """Attach Visual Studio debugger to a local process by PID."""
    return _bridge_call("attach_to_pid", {"pid": validate_pid(pid)})


@mcp.tool(name="vs.set_breakpoint")
def set_breakpoint(file: str, line: int, condition: str = "") -> Any:
    """Set a source breakpoint by absolute file path and 1-based line number."""
    safe_file = validate_breakpoint_file(file, CONFIG.policy)
    safe_line = validate_line(line)
    return _bridge_call(
        "set_breakpoint",
        {"file": safe_file, "line": safe_line, "condition": condition or ""},
    )


@mcp.tool(name="vs.list_breakpoints")
def list_breakpoints() -> Any:
    """List current Visual Studio breakpoints."""
    return _bridge_call("list_breakpoints")


@mcp.tool(name="vs.clear_all_breakpoints")
def clear_all_breakpoints() -> Any:
    """Delete all Visual Studio breakpoints."""
    return _bridge_call("clear_all_breakpoints")


@mcp.tool(name="vs.continue_debugging")
def continue_debugging() -> Any:
    """Continue debuggee execution."""
    return _bridge_call("continue_debugging")


@mcp.tool(name="vs.break_all")
def break_all() -> Any:
    """Break all debugged processes into the Visual Studio debugger."""
    return _bridge_call("break_all")


@mcp.tool(name="vs.step_over")
def step_over() -> Any:
    """Step over the current source line."""
    return _bridge_call("step_over")


@mcp.tool(name="vs.step_into")
def step_into() -> Any:
    """Step into the current source line."""
    return _bridge_call("step_into")


@mcp.tool(name="vs.step_out")
def step_out() -> Any:
    """Step out of the current function."""
    return _bridge_call("step_out")


@mcp.tool(name="vs.get_current_stack")
def get_current_stack() -> Any:
    """Return the current thread call stack while Visual Studio is in break mode."""
    return _bridge_call("get_current_stack")


@mcp.tool(name="vs.evaluate")
def evaluate(expression: str) -> Any:
    """Evaluate an expression in the current Visual Studio debugger context."""
    if not expression.strip():
        raise RuntimeError("Expression is required.")
    return _bridge_call("evaluate", {"expression": expression})


@mcp.tool(name="vs.detach_all")
def detach_all() -> Any:
    """Detach Visual Studio from all debugged processes without killing them."""
    return _bridge_call("detach_all")


def main() -> None:
    mcp.run()


if __name__ == "__main__":
    main()
