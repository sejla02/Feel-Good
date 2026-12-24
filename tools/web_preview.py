"""Serve the local mobile build and proxy its API on the same loopback origin."""
import argparse
from http.client import HTTPConnection
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

ROOT = Path(__file__).resolve().parents[1]
BUILDS = {"mobile": ROOT / "mobile/feel_good_mobile/build/web",
          "admin": ROOT / "desktop/feel_good_desktop/build/web"}


class Preview(SimpleHTTPRequestHandler):
    def __init__(self, *args, directory, **kwargs):
        super().__init__(*args, directory=str(directory), **kwargs)

    def do_GET(self):
        if urlsplit(self.path).path.startswith("/api/"):
            self.proxy()
        else:
            super().do_GET()

    def write_api(self):
        if not urlsplit(self.path).path.startswith("/api/"):
            self.send_error(404)
            return
        self.proxy()

    do_POST = do_PUT = do_DELETE = write_api

    def proxy(self):
        # Browser clients from unrelated origins cannot use this development proxy.
        allowed_origin = f"http://127.0.0.1:{self.server.server_port}"
        if self.headers.get("Origin", allowed_origin) != allowed_origin:
            self.send_error(403)
            return
        try:
            length = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            self.send_error(400)
            return
        if not 0 <= length <= 1024 * 1024:
            self.send_error(413)
            return
        headers = {key: self.headers[key] for key in ("Authorization", "Content-Type") if key in self.headers}
        upstream = HTTPConnection("127.0.0.1", 5080, timeout=15)
        try:
            upstream.request(self.command, self.path, body=self.rfile.read(length) if length else None, headers=headers)
            response = upstream.getresponse()
            body = response.read()
            self.send_response(response.status)
            self.send_header("Content-Type", response.getheader("Content-Type", "application/json"))
            self.send_header("Content-Length", str(len(body)))
            self.send_header("Cache-Control", "no-store")
            self.end_headers()
            self.wfile.write(body)
        except OSError:
            self.send_error(502, "Feel Good API is unavailable")
        finally:
            upstream.close()


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=8765)
    parser.add_argument("--app", choices=BUILDS, default="mobile")
    args = parser.parse_args()
    build = BUILDS[args.app]
    if not (build / "index.html").is_file():
        parser.error("Build the Flutter web application first")
    from functools import partial
    handler = partial(Preview, directory=build)
    with ThreadingHTTPServer(("127.0.0.1", args.port), handler) as server:
        print(f"Feel Good {args.app} preview at http://127.0.0.1:{args.port}/", flush=True)
        server.serve_forever()
