"""假的 WebDAV 服务器（便签同步的自检用，PLAN-v71 手测 5007）：只听 127.0.0.1，东西放在给的临时目录里，能把上传限得很慢、传到一半不再收。

用法：python windows/tools/fake-webdav.py 18924 <目录> [每秒收几 KB，0 = 不限] [收到第几 KB 就不再收，0 = 不停]
- 认 OPTIONS、PROPFIND（Depth 1）、GET、HEAD、PUT（If-None-Match: *）、DELETE、MKCOL、MOVE（Overwrite: F）；用户名密码随便（要有 Basic）。
- 限速、不再收只管超过 1 MB 的 PUT；POST /stall?kb=N 改「收到第几 KB 就不再收」（0 = 放行），不用重开。
- 每个请求一行：方法、几毫秒、几 KB、状态码（不记路径）。
"""
import email.utils
import hashlib
import os
import shutil
import sys
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.parse import unquote, urlparse, parse_qs, quote
from xml.sax.saxutils import escape

ROOT = os.path.abspath(sys.argv[2])
RATE = int(sys.argv[3]) * 1024 if len(sys.argv) > 3 else 0
STALL = [int(sys.argv[4]) * 1024 if len(sys.argv) > 4 else 0]


class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, *_):
        pass

    def local(self, url):
        path = os.path.abspath(os.path.join(ROOT, unquote(urlparse(url).path).strip("/").replace("/", os.sep)))
        if path != ROOT and not path.startswith(ROOT + os.sep):
            raise ValueError("outside")
        return path

    def answer(self, status, body=b"", kind="text/plain", extra=()):
        self.send_response(status)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Content-Type", kind)
        for name, value in extra:
            self.send_header(name, value)
        self.end_headers()
        if self.command != "HEAD":
            self.wfile.write(body)
        print(f"{self.command} {(time.time() - self.began) * 1000:.0f} ms {int(self.headers.get('Content-Length') or 0) // 1024} KB {status}", flush=True)

    def parse_request(self):
        self.began = time.time()
        return super().parse_request()

    def body(self):
        left, got, data = int(self.headers.get("Content-Length") or 0), 0, []
        slow = left > 1024 * 1024
        while left > 0:
            while slow and STALL[0] and got >= STALL[0]:
                time.sleep(0.2)
            step = self.rfile.read(min(left, 16 * 1024))
            if not step:
                raise ConnectionError
            data.append(step)
            left -= len(step)
            got += len(step)
            if slow and RATE:
                time.sleep(len(step) / RATE)
        return b"".join(data)

    def handle_any(self):
        try:
            if self.command == "POST" and self.path.startswith("/stall"):
                STALL[0] = int(parse_qs(urlparse(self.path).query)["kb"][0]) * 1024
                return self.answer(200)
            if self.command == "OPTIONS":
                return self.answer(200, extra=(("DAV", "1"), ("Allow", "OPTIONS, PROPFIND, GET, HEAD, PUT, DELETE, MKCOL, MOVE")))
            data = self.body()
            if not (self.headers.get("Authorization") or "").startswith("Basic "):
                return self.answer(401, extra=(("WWW-Authenticate", 'Basic realm="t"'),))
            path = self.local(self.path)
            return getattr(self, "on_" + self.command.lower())(path, data)
        except (ConnectionError, TimeoutError):
            print(f"{self.command} dropped", flush=True)
            self.close_connection = True

    do_OPTIONS = do_PROPFIND = do_GET = do_HEAD = do_PUT = do_DELETE = do_MKCOL = do_MOVE = do_POST = handle_any

    @staticmethod
    def etag(path):
        info = os.stat(path)
        return '"' + hashlib.sha1(f"{info.st_mtime_ns}-{info.st_size}".encode()).hexdigest()[:16] + '"'

    def on_propfind(self, path, _):
        if not os.path.exists(path):
            return self.answer(404)
        base = urlparse(self.path).path.rstrip("/")
        rows = [(base + "/", path)]
        if os.path.isdir(path) and self.headers.get("Depth") != "0":
            rows += [(f"{base}/{quote(name)}", os.path.join(path, name)) for name in os.listdir(path)]
        xml = ['<?xml version="1.0" encoding="utf-8"?><d:multistatus xmlns:d="DAV:">']
        for href, item in rows:
            folder = os.path.isdir(item)
            xml.append(
                f"<d:response><d:href>{escape(href + ('/' if folder and not href.endswith('/') else ''))}</d:href><d:propstat><d:prop>"
                f"<d:resourcetype>{'<d:collection/>' if folder else ''}</d:resourcetype><d:getetag>{escape(self.etag(item))}</d:getetag>"
                f"<d:getlastmodified>{email.utils.formatdate(os.path.getmtime(item), usegmt=True)}</d:getlastmodified>"
                f"<d:getcontentlength>{0 if folder else os.path.getsize(item)}</d:getcontentlength>"
                "</d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>")
        xml.append("</d:multistatus>")
        self.answer(207, "".join(xml).encode("utf-8"), "application/xml; charset=utf-8")

    def on_get(self, path, _):
        if not os.path.isfile(path):
            return self.answer(404)
        with open(path, "rb") as file:
            self.answer(200, file.read(), "application/octet-stream", (("ETag", self.etag(path)),))

    on_head = on_get

    def on_put(self, path, data):
        if not os.path.isdir(os.path.dirname(path)):
            return self.answer(409)
        existed = os.path.exists(path)
        if existed and self.headers.get("If-None-Match") == "*":
            return self.answer(412)
        with open(path, "wb") as file:
            file.write(data)
        self.answer(204 if existed else 201, extra=(("ETag", self.etag(path)),))

    def on_delete(self, path, _):
        if not os.path.exists(path):
            return self.answer(404)
        shutil.rmtree(path) if os.path.isdir(path) else os.remove(path)
        self.answer(204)

    def on_mkcol(self, path, _):
        if os.path.exists(path):
            return self.answer(405)
        if not os.path.isdir(os.path.dirname(path)):
            return self.answer(409)
        os.mkdir(path)
        self.answer(201)

    def on_move(self, path, _):
        to = self.local(self.headers["Destination"])
        if not os.path.exists(path):
            return self.answer(404)
        if os.path.exists(to) and self.headers.get("Overwrite") == "F":
            return self.answer(412)
        os.replace(path, to)
        self.answer(201)


if __name__ == "__main__":
    os.makedirs(ROOT, exist_ok=True)
    ThreadingHTTPServer(("127.0.0.1", int(sys.argv[1])), Handler).serve_forever()
