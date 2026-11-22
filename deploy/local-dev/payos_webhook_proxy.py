"""Loopback-only relay for a temporary PayOS webhook tunnel; standard library only."""

import argparse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import urllib.error
import urllib.parse
import urllib.request

WEBHOOK_PATH = "/billing-payment/api/billing/payos/webhook"
MAX_BODY = 16384


class WebhookRelay(BaseHTTPRequestHandler):
    def log_message(self, *_):
        pass  # Do not log payment payloads, signatures or URL query strings.

    def setup(self):
        super().setup()
        self.connection.settimeout(10)

    def reply(self, status, body=b"", content_type="application/json"):
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def reject(self):
        self.reply(404)

    do_GET = do_HEAD = do_PUT = do_PATCH = do_DELETE = do_OPTIONS = reject

    def do_POST(self):
        if self.path != WEBHOOK_PATH:
            return self.reply(404)
        lengths = self.headers.get_all("Content-Length", [])
        if self.headers.get("Transfer-Encoding") or len(lengths) != 1 or not lengths[0].isdigit():
            return self.reply(411)
        length = int(lengths[0])
        if length > MAX_BODY:
            return self.reply(413)
        if self.headers.get_content_type() != "application/json":
            return self.reply(415)
        body = self.rfile.read(length)
        if len(body) != length:
            return self.reply(400)
        request = urllib.request.Request(
            self.server.gateway + WEBHOOK_PATH,
            data=body,
            headers={"Content-Type": "application/json"},
            method="POST",
        )
        try:
            response = self.server.forwarder.open(request, timeout=20)
        except urllib.error.HTTPError as error:
            response = error
        except (OSError, urllib.error.URLError):
            return self.reply(502)
        with response:
            result = response.read(65537)
            if len(result) > 65536:
                return self.reply(502)
            self.reply(response.code, result, response.headers.get_content_type())


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *_):
        return None


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--gateway", default="http://127.0.0.1:5001")
    parser.add_argument("--port", type=int, default=8766)
    args = parser.parse_args()
    target = urllib.parse.urlsplit(args.gateway)
    if (target.scheme != "http" or target.hostname not in {"localhost", "127.0.0.1", "::1"}
            or target.username or target.password or target.path not in {"", "/"}
            or target.query or target.fragment):
        parser.error("Gateway must be a loopback HTTP origin without credentials, path or query.")
    server = ThreadingHTTPServer(("127.0.0.1", args.port), WebhookRelay)
    server.gateway = args.gateway.rstrip("/")
    server.forwarder = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())
    print(f"PayOS webhook relay listening on loopback port {args.port}", flush=True)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
