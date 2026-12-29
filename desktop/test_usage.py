"""Loopback-only fixtures for the two real HTTP paths, without any provider key."""
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Thread
import base64
import json
import subprocess

HERE = Path(__file__).resolve().parent


class Fixtures(BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def reply(self, payload, status=200):
        data = json.dumps(payload).encode()
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        assert self.path == "/v1/models"
        self.reply({"data": [{"id": "local-test"}]})

    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        if self.path == "/v1/images/generations":
            image = base64.b64encode((HERE / "thumbs" / "0.png").read_bytes()).decode()
            self.reply({"data": [{"b64_json": image}], "usage": {
                "input_tokens": 123, "output_tokens": 1234, "total_tokens": 1357,
                "input_tokens_details": {"text_tokens": 123}}})
            return
        assert self.path == "/v1/chat/completions"
        if body["model"] == "failed":
            self.reply({"error": "fixture"}, 429)
            return
        obj = {"choices": [{"message": {"content": "test reply"}}]}
        if body["model"] == "local-test":
            obj["usage"] = {"prompt_tokens": 12345, "completion_tokens": 678,
                            "prompt_tokens_details": {"cached_tokens": 55}}
        self.reply(obj)


if __name__ == "__main__":
    with ThreadingHTTPServer(("127.0.0.1", 0), Fixtures) as http:
        Thread(target=http.serve_forever, daemon=True).start()
        try:
            subprocess.run([str(HERE / "UsageChecks.exe"), str(http.server_port)],
                           cwd=HERE, timeout=75, check=True)
        finally:
            http.shutdown()
