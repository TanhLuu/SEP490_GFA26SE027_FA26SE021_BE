"""Actual loopback HTTP contract server. Never imported by production code."""
import json
import threading
import time
from contextlib import contextmanager
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from types import SimpleNamespace


@contextmanager
def controlled_provider(output_marker: str, failure_marker: str):
    state = SimpleNamespace(mode="success", output=output_marker, calls=[], started=threading.Event(), release=threading.Event(),
        active=0, max_active=0, lock=threading.Lock(), delay_seconds=.15, usage={"prompt_tokens": 5, "completion_tokens": 7, "total_tokens": 12})

    class Handler(BaseHTTPRequestHandler):
        def log_message(self, *args): pass

        def do_POST(self):
            with state.lock:
                state.active += 1
                state.max_active = max(state.max_active, state.active)
            try:
                self.respond()
            finally:
                with state.lock:state.active -= 1

        def respond(self):
            request = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
            state.calls.append({"path": self.path, "payload": request, "authorization": self.headers.get("Authorization")})
            mode = state.mode
            if mode == "delay":time.sleep(state.delay_seconds)
            if mode == "blocked":
                state.started.set()
                state.release.wait(5)
            if mode == "timeout": time.sleep(.7)
            status = 200
            if mode == "reject":
                status, document = 401, {"error": failure_marker}
            elif mode == "redirect":
                status, document = 302, {"error": failure_marker}
            elif mode == "missing": document = {"choices": []}
            else:
                document = {"choices": [{"message": {"role": "assistant", "content": state.output}}]}
                if mode != "no-usage": document["usage"] = dict(state.usage)
                if mode == "usage-invalid": document["usage"]["total_tokens"] = -1
            body = (failure_marker if mode == "malformed" else json.dumps(document)).encode()
            try:
                self.send_response(status)
                self.send_header("Content-Type", "application/json")
                self.send_header("X-Controlled-Sensitive-Marker", failure_marker)
                self.send_header("Content-Length", str(len(body)))
                if mode == "redirect": self.send_header("Location", "/must-not-follow")
                self.end_headers()
                self.wfile.write(body)
            except (BrokenPipeError, ConnectionResetError): pass

    server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    state.base_url = f"http://127.0.0.1:{server.server_port}"
    try: yield state
    finally:
        state.release.set()
        server.shutdown()
        server.server_close()
        thread.join(timeout=2)
