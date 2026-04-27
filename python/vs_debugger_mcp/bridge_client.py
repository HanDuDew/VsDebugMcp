from __future__ import annotations

import json
import os
import queue
import subprocess
import sys
import threading
import uuid
from pathlib import Path
from typing import Any


class BridgeError(RuntimeError):
    pass


class BridgeClient:
    def __init__(self, timeout_seconds: float) -> None:
        self._timeout_seconds = timeout_seconds
        self._process: subprocess.Popen[str] | None = None
        self._responses: queue.Queue[dict[str, Any]] = queue.Queue()
        self._lock = threading.Lock()
        self._reader: threading.Thread | None = None
        self._stderr_reader: threading.Thread | None = None

    def close(self) -> None:
        process = self._process
        self._process = None
        if process and process.poll() is None:
            process.terminate()

    def request(self, method: str, params: dict[str, Any] | None = None) -> Any:
        with self._lock:
            process = self._ensure_process()
            request_id = uuid.uuid4().hex
            payload = {
                "id": request_id,
                "method": method,
                "params": params or {},
            }
            assert process.stdin is not None
            try:
                process.stdin.write(json.dumps(payload, separators=(",", ":")) + "\n")
                process.stdin.flush()
            except BrokenPipeError as exc:
                self._process = None
                raise BridgeError("Visual Studio bridge process exited.") from exc

            while True:
                try:
                    response = self._responses.get(timeout=self._timeout_seconds)
                except queue.Empty as exc:
                    raise BridgeError(f"Timed out waiting for bridge response to {method}.") from exc

                if response.get("id") != request_id:
                    continue
                if response.get("ok"):
                    return response.get("result")

                error = response.get("error") or {}
                code = error.get("code", "BRIDGE_ERROR")
                message = error.get("message", "Bridge command failed.")
                raise BridgeError(f"{code}: {message}")

    def _ensure_process(self) -> subprocess.Popen[str]:
        if self._process and self._process.poll() is None:
            return self._process

        command = self._bridge_command()
        self._process = subprocess.Popen(
            command,
            cwd=self._repo_root(),
            stdin=subprocess.PIPE,
            stdout=subprocess.PIPE,
            stderr=subprocess.PIPE,
            text=True,
            encoding="utf-8",
            errors="replace",
            bufsize=1,
        )
        self._reader = threading.Thread(target=self._read_stdout, daemon=True)
        self._reader.start()
        self._stderr_reader = threading.Thread(target=self._read_stderr, daemon=True)
        self._stderr_reader.start()
        return self._process

    def _read_stdout(self) -> None:
        process = self._process
        if not process or not process.stdout:
            return
        for line in process.stdout:
            line = line.strip()
            if not line:
                continue
            try:
                self._responses.put(json.loads(line))
            except json.JSONDecodeError:
                print(f"vs-debugger bridge emitted non-JSON stdout: {line}", file=sys.stderr)

    def _read_stderr(self) -> None:
        process = self._process
        if not process or not process.stderr:
            return
        for line in process.stderr:
            print(f"vs-debugger bridge: {line.rstrip()}", file=sys.stderr)

    def _bridge_command(self) -> list[str]:
        explicit = os.environ.get("VS_DEBUG_BRIDGE_EXE")
        if explicit:
            return [explicit]

        project = self._repo_root() / "csharp" / "VsDebugBridge" / "VsDebugBridge.csproj"
        return ["dotnet", "run", "--project", str(project), "--configuration", "Debug"]

    @staticmethod
    def _repo_root() -> Path:
        return Path(__file__).resolve().parents[2]
