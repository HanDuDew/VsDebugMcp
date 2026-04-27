from __future__ import annotations

import json
import os
import time
import uuid
from pathlib import Path
from typing import Any, BinaryIO


class VsixClientError(RuntimeError):
    pass


class VsixClient:
    def __init__(self, pipe_name: str, timeout_seconds: float) -> None:
        self._pipe_path = rf"\\.\pipe\{pipe_name}"
        self._timeout_seconds = timeout_seconds

    def request(self, method: str, params: dict[str, Any] | None = None) -> Any:
        request_id = uuid.uuid4().hex
        payload = {
            "id": request_id,
            "method": method,
            "params": params or {},
        }

        with self._open_pipe() as pipe:
            body = json.dumps(payload, separators=(",", ":")).encode("utf-8") + b"\n"
            pipe.write(body)
            pipe.flush()

            raw_response = pipe.readline()
            if not raw_response:
                raise VsixClientError("VSIX command pipe closed without a response.")

        try:
            response = json.loads(raw_response.decode("utf-8"))
        except json.JSONDecodeError as exc:
            raise VsixClientError(f"VSIX returned invalid JSON: {raw_response!r}") from exc

        response_id = response.get("id", response.get("Id"))
        if response_id != request_id:
            raise VsixClientError("VSIX returned a response with a mismatched request id.")
        if response.get("ok", response.get("Ok")):
            return response.get("result", response.get("Result"))

        error = response.get("error", response.get("Error")) or {}
        code = error.get("code", "VSIX_ERROR")
        message = error.get("message", "VSIX command failed.")
        raise VsixClientError(f"{code}: {message}")

    def _open_pipe(self) -> BinaryIO:
        deadline = time.monotonic() + self._timeout_seconds
        last_error: OSError | None = None
        while time.monotonic() < deadline:
            try:
                return Path(self._pipe_path).open("r+b", buffering=0)
            except OSError as exc:
                last_error = exc
                time.sleep(0.1)

        detail = f": {last_error}" if last_error else ""
        raise VsixClientError(
            f"Could not connect to Visual Studio VS Debug MCP pipe {self._pipe_path}{detail}. "
            "Install/load the VSIX in Visual Studio first."
        )
