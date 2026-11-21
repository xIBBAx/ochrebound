"""Minimal MCP (Streamable HTTP) client for the project's Unity-MCP server (IvanMurzak/Unity-MCP, ai-game-developer).

    python3 tools/mcp/unity_mcp.py list                      # tool names
    python3 tools/mcp/unity_mcp.py call <tool> '<json args>'  # call one tool, print the result text
    python3 tools/mcp/unity_mcp.py schema <tool>

Reads the endpoint and Authorization header from unity/Ochrebound/.mcp.json at run time and never prints the
token (that file is git-ignored). Lets a Claude session that did not start inside unity/Ochrebound, and so did
not load the project-scoped MCP config, still drive the live Editor through the same server.
"""
import json
import sys
import urllib.request
from pathlib import Path

CFG = Path(__file__).resolve().parents[2] / "unity/Ochrebound/.mcp.json"


class Client:
    def __init__(self):
        s = json.loads(CFG.read_text())["mcpServers"]["ai-game-developer"]
        self.url, self.headers, self.sid, self.n = s["url"], dict(s.get("headers", {})), None, 0

    def _post(self, msg, timeout=120):
        h = {"Content-Type": "application/json", "Accept": "application/json, text/event-stream", **self.headers}
        if self.sid:
            h["Mcp-Session-Id"] = self.sid
        req = urllib.request.Request(self.url, data=json.dumps(msg).encode(), headers=h, method="POST")
        with urllib.request.urlopen(req, timeout=timeout) as r:
            self.sid = r.headers.get("Mcp-Session-Id", self.sid)
            body = r.read().decode("utf-8", "replace")
            ctype = r.headers.get("Content-Type", "")
        if not body.strip():
            return None
        if "text/event-stream" in ctype:
            out = None
            for line in body.splitlines():
                if line.startswith("data:"):
                    try:
                        m = json.loads(line[5:].strip())
                    except json.JSONDecodeError:
                        continue
                    if m.get("id") == msg.get("id"):
                        out = m
            return out
        return json.loads(body)

    def rpc(self, method, params=None, timeout=120):
        self.n += 1
        r = self._post({"jsonrpc": "2.0", "id": self.n, "method": method, "params": params or {}}, timeout)
        if r and "error" in r:
            raise RuntimeError(json.dumps(r["error"])[:2000])
        return r["result"] if r else None

    def open(self):
        self.rpc("initialize", {"protocolVersion": "2025-03-26", "capabilities": {},
                                "clientInfo": {"name": "ochrebound-rc", "version": "1"}})
        self._post({"jsonrpc": "2.0", "method": "notifications/initialized"})
        return self

    def call(self, tool, args, timeout=600):
        return self.rpc("tools/call", {"name": tool, "arguments": args}, timeout)


def text_of(res):
    parts = []
    for c in (res or {}).get("content", []):
        if c.get("type") == "text":
            parts.append(c["text"])
        else:
            parts.append(f"[{c.get('type')} content, {len(json.dumps(c))} bytes]")
    if res and res.get("structuredContent") and not parts:
        parts.append(json.dumps(res["structuredContent"])[:20000])
    return "\n".join(parts)


def main():
    c = Client().open()
    cmd = sys.argv[1] if len(sys.argv) > 1 else "list"
    if cmd == "list":
        for t in c.rpc("tools/list")["tools"]:
            print(t["name"], "-", (t.get("description") or "").split("\n")[0][:110])
    elif cmd == "schema":
        for t in c.rpc("tools/list")["tools"]:
            if t["name"] == sys.argv[2]:
                print(json.dumps(t, indent=1)[:6000])
    elif cmd == "call":
        args = json.loads(sys.argv[3]) if len(sys.argv) > 3 else {}
        res = c.call(sys.argv[2], args)
        print(text_of(res)[:int(sys.argv[4]) if len(sys.argv) > 4 else 20000])
        if res and res.get("isError"):
            sys.exit(2)


if __name__ == "__main__":
    main()
