from __future__ import annotations

from pathlib import Path

from .config import PolicyConfig


class PolicyError(ValueError):
    pass


def normalize_process_name(process_name: str) -> str:
    name = Path(process_name).name.lower()
    if not name:
        raise PolicyError("Process name is required.")
    return name


def validate_process_name(process_name: str, config: PolicyConfig) -> str:
    name = normalize_process_name(process_name)
    if name in config.blocked_process_names:
        raise PolicyError(f"Attaching to {name} is blocked by policy.")
    if config.allowed_process_names and name not in config.allowed_process_names:
        allowed = ", ".join(config.allowed_process_names)
        raise PolicyError(f"Attaching to {name} is not allowed by policy. Allowed: {allowed}")
    return name


def validate_pid(pid: int) -> int:
    if pid <= 0:
        raise PolicyError("PID must be a positive integer.")
    return pid


def validate_breakpoint_file(file: str, config: PolicyConfig) -> str:
    path = Path(file).expanduser()
    if not path.is_absolute():
        raise PolicyError("Breakpoint file path must be absolute.")
    if config.require_existing_breakpoint_files and not path.exists():
        raise PolicyError(f"Breakpoint file does not exist: {path}")
    return str(path)


def validate_line(line: int) -> int:
    if line <= 0:
        raise PolicyError("Breakpoint line must be a positive integer.")
    return line
