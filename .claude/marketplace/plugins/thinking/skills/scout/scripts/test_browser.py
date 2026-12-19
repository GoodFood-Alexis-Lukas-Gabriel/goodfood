#!/usr/bin/env python3
"""Tests of the tab choice of browser.mjs, with a fake debugging port: no browser is started.
Run: python3 -m unittest discover -s .claude/marketplace/plugins/thinking/skills/scout/scripts"""
import json
import shutil
import subprocess
import threading
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

SCRIPT = Path(__file__).resolve().parent / "browser.mjs"
OPEN_TAB_ADDRESS = "http://site.invalid/search?q=chats"


class FakeDebuggingPort(BaseHTTPRequestHandler):
    """One tab is already open. Asking for a new tab is recorded, then refused, which ends the script."""

    def answer(self, status, body):
        self.send_response(status)
        self.end_headers()
        self.wfile.write(json.dumps(body).encode())

    def do_GET(self):
        tab = {"type": "page", "url": OPEN_TAB_ADDRESS, "webSocketDebuggerUrl": "ws://127.0.0.1:1/none"}
        self.answer(200, [tab] if self.path == "/json/list" else {})

    def do_PUT(self):
        self.server.new_tabs.append(self.path)
        self.answer(500, {})

    def log_message(self, *args):
        pass


@unittest.skipUnless(shutil.which("node"), "node absent")
class TabChoiceTest(unittest.TestCase):
    def setUp(self):
        self.server = ThreadingHTTPServer(("127.0.0.1", 0), FakeDebuggingPort)
        self.server.new_tabs = []
        threading.Thread(target=self.server.serve_forever, daemon=True).start()
        self.addCleanup(self.server.server_close)
        self.addCleanup(self.server.shutdown)

    def new_tabs_asked_for(self, address):
        subprocess.run(["node", str(SCRIPT), "open", address, "--port", str(self.server.server_port)],
                       capture_output=True, timeout=30)
        return len(self.server.new_tabs)

    def test_another_query_opens_another_tab(self):
        self.assertEqual(self.new_tabs_asked_for("http://site.invalid/search?q=chiens"), 1)

    def test_same_address_reuses_the_tab(self):
        self.assertEqual(self.new_tabs_asked_for(OPEN_TAB_ADDRESS + "#section"), 0)


if __name__ == "__main__":
    unittest.main()
