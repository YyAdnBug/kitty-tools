# 用 Edge 无头模式把 gen/html 里的每一页拍成 PNG（images/），缩放和窗口大小照 gt_html.json。
import json
import os
import subprocess
import sys

S = sys.argv[1]
cases = json.load(open(os.path.join(S, "gen", "html", "gt_html.json"), encoding="utf-8"))
edge = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"
for name, c in cases.items():
    out = os.path.normpath(os.path.join(S, "images", name + ".png"))
    src = "file:///" + os.path.join(S, "gen", "html", name + ".html").replace("\\", "/")
    args = [edge, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--no-first-run", "--no-default-browser-check",
            "--disable-extensions", "--user-data-dir=" + os.path.normpath(os.path.join(S, "edge-profile")),
            "--force-device-scale-factor=%s" % c["scale"], "--window-size=%d,%d" % (c["width"], c["height"]),
            "--screenshot=" + out, src]
    r = subprocess.run(args, capture_output=True, timeout=60)
    print(name, r.returncode, os.path.exists(out) and os.path.getsize(out))
