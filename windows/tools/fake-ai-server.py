"""假的大模型服务（PLAN-v60 自检用）：只听 127.0.0.1，把收到的请求体记下来，按 SSE 一段段吐「译文」（原文转大写，前面加「译：」）。

用法：python windows/tools/fake-ai-server.py 18923
- POST /v1/chat/completions（OpenAI 兼容）、POST /v1/messages（Anthropic）；GET /requests 交出收到的请求体（JSON 数组）、GET /reset 清空。
- 原文**最后一段**里的记号决定怎么答（接长了的整篇会一直带着前面的记号）：SLOW 每段隔 0.15 s（平时 0.02 s）；CUT 译一半就说到了输出上限；BREAK 第一次 503、再来就正常。
- 请求体里有 bogus_param 就回 400「Unknown parameter: 'bogus_param'.」（附加请求参数写错时服务商的反应）。
"""
import json
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

requests, broken, lock = [], set(), threading.Lock()


class Server(ThreadingHTTPServer):
    # 默认只排 5 个连接，机器忙的时候会连不上
    request_queue_size = 64


class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.0"

    def log_message(self, *_):
        pass

    def reply(self, status, value):
        data = json.dumps(value, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def do_GET(self):
        with lock:
            if self.path == "/reset":
                requests.clear()
                broken.clear()
            self.reply(200, list(requests))

    def do_POST(self):
        body = json.loads(self.rfile.read(int(self.headers["Content-Length"])))
        text = body["messages"][-1]["content"]
        mark = text.rsplit("\n\n", 1)[-1]
        with lock:
            requests.append(body)
            first = (body["model"], text) not in broken
            broken.add((body["model"], text))
        if "bogus_param" in body:
            return self.reply(400, {"error": {"message": "Unknown parameter: 'bogus_param'.", "type": "invalid_request_error"}})
        if "BREAK" in mark and first:
            return self.reply(503, {"error": {"message": "The server is overloaded, try again."}})

        result = "译：" + text.upper()
        cut = "CUT" in mark
        if cut:
            result = result[: len(result) // 2]
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream; charset=utf-8")
        self.end_headers()
        anthropic = self.path.endswith("/messages")
        try:
            for start in range(0, len(result), 6):
                piece = result[start : start + 6]
                self.event({"type": "content_block_delta", "delta": {"type": "text_delta", "text": piece}} if anthropic
                           else {"choices": [{"delta": {"content": piece}}]})
                time.sleep(0.15 if "SLOW" in mark else 0.02)
            if anthropic:
                self.event({"type": "message_delta", "delta": {"stop_reason": "max_tokens" if cut else "end_turn"}})
                self.event({"type": "message_stop"})
            else:
                self.event({"choices": [{"delta": {}, "finish_reason": "length" if cut else "stop"}]})
                self.wfile.write(b"data: [DONE]\n\n")
        except (BrokenPipeError, ConnectionError):
            pass

    def event(self, value):
        self.wfile.write(("data: " + json.dumps(value, ensure_ascii=False) + "\n\n").encode("utf-8"))
        self.wfile.flush()


if __name__ == "__main__":
    Server(("127.0.0.1", int(sys.argv[1]) if len(sys.argv) > 1 else 18923), Handler).serve_forever()
