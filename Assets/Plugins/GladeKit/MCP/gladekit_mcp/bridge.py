"""
HTTP client for the Unity bridge server (localhost:8768 by default —
see current_bridge_url() for per-call port re-discovery).

The Unity bridge runs inside the Unity Editor and exposes:
  GET  /api/health             — liveness check
  POST /api/tools/execute      — run a named tool with JSON args
  POST /api/context/gather     — gather scene + project context
  GET  /api/compilation/status — check if Unity is compiling
"""

from __future__ import annotations

import asyncio
import json
import os
import tempfile
from typing import Any, Optional

import httpx

def _read_port_file() -> Optional[str]:
    """Read the Unity-written port file and return the bridge URL, or None.

    The file is the authoritative source — it reflects the actual port
    Unity bound to (which may differ from the default if it auto-fell-back)."""
    port_file = os.path.join(tempfile.gettempdir(), "gladekit_bridge_port.txt")
    try:
        with open(port_file) as f:
            port = f.read().strip()
            if port.isdigit():
                return f"http://127.0.0.1:{port}"
    except Exception:
        pass
    return None


def current_bridge_url() -> str:
    """Resolve the bridge URL per call.

    Unity's bridge port can CHANGE while this process runs: every domain
    reload / editor restart rebinds TcpHttpServer, possibly to a fallback
    port (see UnityBridgeServer.StartServer), and rewrites the port file.
    Long-lived MCP processes must therefore NOT bake the URL in at import
    time — re-read the port file on each call. Precedence lives here and
    only here: UNITY_BRIDGE_URL env override > port file > hard-coded default.
    """
    url = os.environ.get("UNITY_BRIDGE_URL")
    if url:
        return url
    return _read_port_file() or "http://127.0.0.1:8768"


# Import-time snapshot for one-shot CLI defaults / startup banners only.
# Long-lived request paths resolve per call via current_bridge_url().
DEFAULT_BRIDGE_URL = current_bridge_url()

TOOL_EXECUTE_TIMEOUT = 30.0
CONTEXT_GATHER_TIMEOUT = 20.0
COMPILATION_WAIT_TIMEOUT = 90.0
COMPILATION_POLL_INTERVAL = 1.5


class UnityBridgeError(Exception):
    """Raised when the Unity bridge is unreachable or returns an unexpected error."""


# Shared HTTP client — keepalive connections avoid the TCP-connect tax on every
# bridge call. Lazily created inside an async context so we don't bind to a
# loop the caller doesn't own.
_client: Optional[httpx.AsyncClient] = None


def _get_client() -> httpx.AsyncClient:
    global _client
    if _client is None:
        _client = httpx.AsyncClient(
            limits=httpx.Limits(max_keepalive_connections=5, keepalive_expiry=30.0),
            trust_env=False,  # Unity bridge is always localhost, never proxy
        )
    return _client


async def aclose_client() -> None:
    """Close the shared client. Safe to call multiple times."""
    global _client
    if _client is not None:
        await _client.aclose()
        _client = None


async def _request(
    method: str,
    path: str,
    *,
    bridge_url: Optional[str] = None,
    json_body: Optional[dict] = None,
    timeout: float = TOOL_EXECUTE_TIMEOUT,
) -> httpx.Response:
    """One HTTP request against the Unity bridge, with self-healing transport.

    Every bridge endpoint goes through this primitive so healing is a
    property of the transport layer, not of individual functions:

    - The URL is resolved per call — Unity's port can change across domain
      reloads (see current_bridge_url).
    - On a transport-level failure (ReadTimeout / ConnectError / keepalive
      connection poisoned by a Unity restart), the shared pool is recycled,
      the port re-resolved, and the request retried once on fresh
      connections. Recycling may cut concurrent in-flight requests short —
      their own retry through this primitive then heals them too.
    - A second transport failure propagates to the caller's error handling.
    """
    if bridge_url is None:
        bridge_url = current_bridge_url()
    try:
        return await _get_client().request(
            method,
            f"{bridge_url}{path}",
            json=json_body,
            timeout=timeout,
            headers={"Content-Type": "application/json"},
        )
    except httpx.TransportError:
        await aclose_client()
        return await _get_client().request(
            method,
            f"{current_bridge_url()}{path}",
            json=json_body,
            timeout=timeout,
            headers={"Content-Type": "application/json"},
        )


# ── Health / availability ────────────────────────────────────────────────────


async def check_health(bridge_url: Optional[str] = None) -> dict:
    """Ping /api/health. Returns health dict or raises UnityBridgeError."""
    try:
        resp = await _request("GET", "/api/health", bridge_url=bridge_url, timeout=5.0)
        resp.raise_for_status()
        return resp.json()
    except Exception as exc:
        raise UnityBridgeError(f"Unity bridge not reachable at {bridge_url or current_bridge_url()}: {exc}") from exc


async def is_available(bridge_url: Optional[str] = None) -> bool:
    """Return True if the Unity bridge is running and healthy."""
    try:
        health = await check_health(bridge_url)
        return health.get("status") == "ok"
    except UnityBridgeError:
        return False


# ── Tool execution ───────────────────────────────────────────────────────────


async def execute_tool(
    tool_name: str,
    arguments: dict[str, Any],
    bridge_url: Optional[str] = None,
    timeout: float = TOOL_EXECUTE_TIMEOUT,
    wait_for_compilation: bool = True,
) -> str:
    """
    Execute a named tool against the Unity bridge.

    Returns a JSON string with the tool result. On errors, returns a JSON
    error object rather than raising so the MCP client can display it.
    """
    body = {"toolName": tool_name, "arguments": json.dumps(arguments)}

    try:
        resp = await _request(
            "POST", "/api/tools/execute", bridge_url=bridge_url, json_body=body, timeout=timeout
        )
        data = resp.json()
    except Exception as exc:
        detail = str(exc) or type(exc).__name__
        return json.dumps({"success": False, "message": f"Unity bridge error for {tool_name}: {detail}"})

    if not data.get("success"):
        return json.dumps(
            {
                "success": False,
                "message": data.get("error") or "Tool execution failed in Unity",
            }
        )

    # Some tools trigger C# compilation (e.g. create_script). Wait for it.
    # The wait resolves the bridge URL per poll — a compilation-triggered
    # domain reload may rebind the port mid-wait.
    if wait_for_compilation and data.get("requiresCompilation"):
        baseline_count = data.get("compilationCount", -1)
        await _wait_for_compilation(baseline_count=baseline_count)

    result_str = data.get("result")
    if result_str is None:
        return json.dumps({"success": True, "message": "Tool executed"})
    return result_str


# ── Batch execution ──────────────────────────────────────────────────────────


async def execute_batch(
    calls: list[dict],
    bridge_url: Optional[str] = None,
    timeout: float = TOOL_EXECUTE_TIMEOUT * 2,
) -> list[dict]:
    """
    Execute multiple tool calls in a single HTTP request to the Unity bridge.

    Each call is a dict with 'toolName' and 'arguments' (dict, not string).
    Returns a list of result dicts with 'toolName', 'success', 'result'/'error'.
    On transport-level failure, returns a single-element list with the error.
    """
    body = {
        "calls": [
            {
                "toolName": c["toolName"],
                "arguments": json.dumps(c.get("arguments", {})),
            }
            for c in calls
        ]
    }

    try:
        resp = await _request(
            "POST", "/api/batch", bridge_url=bridge_url, json_body=body, timeout=timeout
        )
        data = resp.json()
    except Exception as exc:
        return [{"toolName": "batch", "success": False, "error": f"Unity bridge error: {exc}"}]

    if not data.get("success"):
        return [{"toolName": "batch", "success": False, "error": data.get("error", "Batch execution failed")}]

    results = data.get("results", [])

    # Check if any tool requires compilation and wait once at the end
    any_compilation = any(r.get("requiresCompilation") for r in results)
    if any_compilation:
        await _wait_for_compilation()

    return results


# ── Scene context ────────────────────────────────────────────────────────────


async def gather_scene_context(bridge_url: Optional[str] = None) -> dict:
    """
    Call /api/context/gather and return the parsed context dict.

    Returns keys like sceneHierarchy, scripts, projectInfo, etc.
    Raises UnityBridgeError if the bridge is unreachable.
    """
    try:
        resp = await _request(
            "POST", "/api/context/gather", bridge_url=bridge_url, timeout=CONTEXT_GATHER_TIMEOUT
        )
        outer = resp.json()
    except Exception as exc:
        raise UnityBridgeError(f"Could not gather scene context: {exc}") from exc

    context_raw = outer.get("context", "{}")
    if isinstance(context_raw, str):
        try:
            return json.loads(context_raw)
        except json.JSONDecodeError as exc:
            raise UnityBridgeError(f"Could not parse context JSON: {exc}") from exc
    return context_raw


# ── Compilation wait ─────────────────────────────────────────────────────────


async def _wait_for_compilation(
    timeout_seconds: float = COMPILATION_WAIT_TIMEOUT,
    baseline_count: int = -1,
) -> None:
    """
    Poll /api/compilation/status until Unity finishes compiling or timeout expires.

    Uses compilationCount to avoid a race condition: Unity may not have started
    compiling yet when we first poll, so checking isCompiling alone can return
    a false "idle" immediately.  If baseline_count is provided (from the tool
    response), we wait until compilationCount > baseline_count, which means a
    new compilation has actually completed.

    Each poll resolves the bridge URL afresh: the compilation being waited on
    triggers a domain reload that may rebind the bridge port mid-wait, and a
    URL frozen at call time would burn the full timeout polling a dead port.
    """
    elapsed = 0.0
    saw_compiling = False
    while elapsed < timeout_seconds:
        try:
            resp = await _request("GET", "/api/compilation/status", timeout=5.0)
            status = resp.json()
            is_compiling = status.get("isCompiling", False)
            current_count = status.get("compilationCount", -1)

            if is_compiling:
                saw_compiling = True

            # If we have a baseline count, wait for it to increment
            if baseline_count >= 0 and current_count > baseline_count:
                return  # A new compilation completed

            # Fallback: if we saw compiling start, wait for it to finish
            if saw_compiling and not is_compiling:
                return

        except Exception:
            pass
        await asyncio.sleep(COMPILATION_POLL_INTERVAL)
        elapsed += COMPILATION_POLL_INTERVAL
