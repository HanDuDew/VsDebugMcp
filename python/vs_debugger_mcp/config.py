from __future__ import annotations

import json
import os
from dataclasses import dataclass
from pathlib import Path
from typing import Any


@dataclass(frozen=True)
class BridgeConfig:
    request_timeout_seconds: float = 10.0
    pipe_name: str = "vs-debug-mcp"


@dataclass(frozen=True)
class PolicyConfig:
    blocked_process_names: tuple[str, ...] = (
        "lsass.exe",
        "csrss.exe",
        "wininit.exe",
        "services.exe",
    )
    allowed_process_names: tuple[str, ...] = ()
    require_existing_breakpoint_files: bool = True


@dataclass(frozen=True)
class ServerConfig:
    bridge: BridgeConfig
    policy: PolicyConfig


def load_config() -> ServerConfig:
    config_path = Path(
        os.environ.get(
            "VS_DEBUGGER_MCP_CONFIG",
            Path(__file__).with_name("config.json"),
        )
    )
    raw: dict[str, Any] = {}
    if config_path.exists():
        raw = json.loads(config_path.read_text(encoding="utf-8"))

    bridge = raw.get("bridge", {})
    policy = raw.get("policy", {})

    return ServerConfig(
        bridge=BridgeConfig(
            request_timeout_seconds=float(bridge.get("request_timeout_seconds", 10.0)),
            pipe_name=str(bridge.get("pipe_name", "vs-debug-mcp")),
        ),
        policy=PolicyConfig(
            blocked_process_names=tuple(
                name.lower() for name in policy.get("blocked_process_names", PolicyConfig.blocked_process_names)
            ),
            allowed_process_names=tuple(
                name.lower() for name in policy.get("allowed_process_names", ())
            ),
            require_existing_breakpoint_files=bool(
                policy.get("require_existing_breakpoint_files", True)
            ),
        ),
    )
