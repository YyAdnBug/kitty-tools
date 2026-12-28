# 生成测试截图用的 HTML 和标准答案（gt.json）。截图由 Edge 无头模式拍（run_edge.ps1）。
import html
import io
import json
import os
import sys

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
cases = {}


def page(name, width, height, body, css, gt, scale=1):
    doc = f"""<!doctype html><html><head><meta charset="utf-8"><style>
html,body{{margin:0;padding:0}} body{{width:{width}px;height:{height}px;overflow:hidden}}
{css}</style></head><body>{body}</body></html>"""
    io.open(os.path.join(OUT, name + ".html"), "w", encoding="utf-8").write(doc)
    cases[name] = {"width": width, "height": height, "scale": scale, "gt": gt}


e = html.escape

# 1/2 聊天气泡（14px 雅黑，灰底、白 / 绿气泡）
chat = [
    ("t", "下午 3:42"),
    ("l", "明天下午三点开会，记得带上周的报表。"),
    ("r", "好的，会议室在几楼？"),
    ("l", "8楼 805，投影仪已经调好了。"),
    ("r", "收到！我顺便把 Q3 的数据也整理一下"),
    ("l", "快递单号是 SF1234567890，预计周五送到。"),
    ("r", "密码改成 Kitty@2026 了，别告诉别人哈"),
    ("l", "下载链接：https://pan.example.com/s/1aB2cD 提取码 x7k9"),
    ("t", "下午 4:05"),
    ("l", "老师说作业要在 12 月 20 日（周六）前交，字数不少于 3000 字。"),
    ("r", "那我今晚先把提纲写出来，“引言”部分你帮我看看？"),
]
chat_css = """body{background:#EDEDED;font:14px/1.5 "Microsoft YaHei";color:#191919}
.w{padding:12px 16px}.t{text-align:center;color:#999;font-size:12px;margin:10px 0}
.m{display:flex;margin:10px 0}.m.r{justify-content:flex-end}
.b{max-width:330px;padding:9px 12px;border-radius:4px;background:#fff}.r .b{background:#95EC69}
.a{width:36px;height:36px;border-radius:4px;background:#7aa6d8;flex:none;margin:0 10px}.r .a{background:#d8a07a;order:2}"""
chat_body = '<div class="w">' + "".join(
    f'<div class="t">{e(s)}</div>' if k == "t" else f'<div class="m {k}"><div class="a"></div><div class="b">{e(s)}</div></div>'
    for k, s in chat) + "</div>"
chat_gt = [s for _, s in chat]
page("01_chat_100", 520, 720, chat_body, chat_css, chat_gt)
page("02_chat_150", 520, 720, chat_body, chat_css, chat_gt, scale=1.5)

# 3 文章（16px 雅黑）
article = [
    "冬季用电高峰来临，多地启动有序用电方案",
    "据《城市日报》12 月 15 日报道，受寒潮影响，本周全市最高用电负荷预计突破 1,860 万千瓦，较去年同期增长 7.3%。供电公司提醒市民：空调制热温度建议设在 18～20℃；离家时请关闭电暖器、热水器等大功率电器。",
    "“今年我们新增了 26 座储能站，”负责人介绍，“遇到极端天气，可以在 15 分钟内完成负荷调配。”此外，居民可通过“网上国网”App 查询实时电价——峰时段为 8:00–22:00，谷时段为 22:00–次日 8:00。",
]
art_css = """body{background:#fff;font:16px/1.8 "Microsoft YaHei";color:#222}.w{padding:20px 24px}
h1{font-size:22px;margin:0 0 12px}p{margin:0 0 12px;text-indent:2em}"""
art_body = f'<div class="w"><h1>{e(article[0])}</h1>' + "".join(f"<p>{e(p)}</p>" for p in article[1:]) + "</div>"
page("03_article_100", 680, 420, art_body, art_css, article)

# 4 设置页小字（12px，灰色说明）
ui = [
    ("自动更新", "有新版本时提醒我，下载完成后重启生效"),
    ("缓存占用 1.2 GB", "上次清理：2026-11-30 21:47"),
    ("数据位置", "D:\\Apps\\Kitty Tools\\data"),
    ("开机自启", "已开启 · 登录 Windows 后在托盘里运行"),
    ("快捷键", "Alt + O 识字，Alt + A 截图，Ctrl + Shift + V 剪贴板"),
    ("隐私", "不记录密码框和银行类 App 里复制的内容"),
]
ui_css = """body{background:#F7F7F7;font:12px/1.4 "Microsoft YaHei";color:#1a1a1a}.w{padding:10px 14px}
.row{background:#fff;border-radius:6px;padding:8px 12px;margin:0 0 6px}.s{color:#666;margin-top:2px}"""
ui_body = '<div class="w">' + "".join(f'<div class="row"><div>{e(a)}</div><div class="s">{e(b)}</div></div>' for a, b in ui) + "</div>"
page("04_ui_small_12", 420, 340, ui_body, ui_css, [x for p in ui for x in p])

# 5 深色（13px，浅字深底）
dark = [
    "构建失败：找不到文件 config.json（第 42 行）",
    "警告：变量 retryCount 已声明但从未使用",
    "已用时 3.25 秒，共 128 个测试，通过 127 个，失败 1 个",
    "提示：运行 npm install 后再试一次",
    "输出目录 /home/dev/project/dist 已清空",
]
dark_css = """body{background:#1E1E1E;font:13px/1.7 "Microsoft YaHei";color:#D4D4D4}.w{padding:12px 16px}
.e{color:#F48771}.y{color:#CCA700}"""
dark_cls = ["e", "y", "", "", ""]
dark_body = '<div class="w">' + "".join(f'<div class="{c}">{e(s)}</div>' for c, s in zip(dark_cls, dark)) + "</div>"
page("05_dark_13", 520, 160, dark_body, dark_css, dark)

# 6 技术混排（14px，行内代码）
tech = [
    ("调用 ", "getUserInfo(user_id)", " 时返回 404，先检查 "),
    ("", "API_BASE_URL", " 是否以 / 结尾。"),
    ("把 ", "max_retries", " 从 3 改成 5，超时设为 30s。"),
    ("版本 ", "v2.14.0-beta.3", " 修复了 Windows 10 上的崩溃。"),
    ("日志在 ", "%LOCALAPPDATA%\\KittyTools\\logs", " 下。"),
]
tech_css = """body{background:#fff;font:14px/2 "Microsoft YaHei";color:#24292f}.w{padding:12px 16px}
code{font:13px Consolas,monospace;background:#eff1f3;padding:2px 5px;border-radius:4px;color:#cf222e}"""
tech_body = '<div class="w">' + "".join(f"<div>{e(a)}<code>{e(b)}</code>{e(c)}</div>" for a, b, c in tech) + "</div>"
page("06_tech_mixed_14", 560, 190, tech_body, tech_css, ["".join(t) for t in tech])

# 7 表格（数字多）
table = [
    ["订单号", "日期", "金额", "状态"],
    ["20261216001", "2026-12-16", "¥1,299.00", "已发货"],
    ["20261215087", "2026-12-15", "¥86.50", "待付款"],
    ["20261214332", "2026-12-14", "¥12,480.00", "已退款"],
    ["20261213019", "2026-12-13", "¥0.99", "已完成"],
]
tab_css = """body{background:#fff;font:14px "Microsoft YaHei";color:#333}.w{padding:12px}
table{border-collapse:collapse}td{border:1px solid #ddd;padding:7px 14px}tr:first-child td{background:#f5f5f5;font-weight:bold}"""
tab_body = '<div class="w"><table>' + "".join("<tr>" + "".join(f"<td>{e(c)}</td>" for c in r) + "</tr>" for r in table) + "</table></div>"
page("07_table_14", 520, 230, tab_body, tab_css, [" ".join(r) for r in table])

# 8 英文段落（14px Segoe UI）
eng = [
    "Release notes for version 3.8.1",
    "We fixed a crash that happened when the clipboard contained a very large image (over 40 MB). Search is now 2x faster on long histories, and the \"Paste as plain text\" option remembers your last choice.",
    "Known issue: on some laptops with hybrid graphics, the first screenshot after waking from sleep may appear black. Restarting the app fixes it.",
]
eng_css = """body{background:#fff;font:14px/1.6 "Segoe UI";color:#1f1f1f}.w{padding:14px 18px}h2{font-size:18px;margin:0 0 8px}p{margin:0 0 10px}"""
eng_body = f'<div class="w"><h2>{e(eng[0])}</h2>' + "".join(f"<p>{e(p)}</p>" for p in eng[1:]) + "</div>"
page("08_english_14", 600, 260, eng_body, eng_css, eng)

# 9 宋体 12px 公文
song = [
    "关于调整春节放假安排的通知",
    "各部门：",
    "根据国务院办公厅通知精神，结合我单位实际，现将 2027 年春节放假安排通知如下：2 月 5 日（星期五）至 2 月 13 日（星期六）放假调休，共 9 天。1 月 31 日（星期日）、2 月 20 日（星期六）上班。",
    "节假日期间，各部门要妥善安排好值班和安全保卫等工作，遇有重大突发事件，要按规定及时报告并妥善处置。",
    "综合办公室",
    "2026 年 12 月 16 日",
]
song_css = """body{background:#fff;font:12px/1.8 SimSun;color:#000}.w{padding:16px 22px}
.c{text-align:center;font-size:16px;font-weight:bold;margin-bottom:8px}p{margin:0;text-indent:2em}.rt{text-align:right}"""
song_body = (f'<div class="w"><div class="c">{e(song[0])}</div><div>{e(song[1])}</div>' + "".join(f"<p>{e(p)}</p>" for p in song[2:4])
             + f'<div class="rt">{e(song[4])}</div><div class="rt">{e(song[5])}</div></div>')
page("09_simsun_12", 560, 260, song_body, song_css, song)

# 10 彩色横幅、按钮
banners = [
    ("#FFF4CE", "#7A5A00", "系统将于今晚 23:00 至次日 01:00 维护，期间无法下单"),
    ("#1677FF", "#FFFFFF", "立即领取 50 元优惠券"),
    ("#FFF1F0", "#CF1322", "库存仅剩 3 件，24 小时内发货"),
    ("#FA8C16", "#FFFFFF", "限时秒杀 · 距结束 02:17:45"),
    ("#E6F4FF", "#0958D9", "您有 2 条新消息，点击查看"),
    ("#52C41A", "#FFFFFF", "支付成功！订单已提交"),
]
ban_css = """body{background:#fff;font:14px "Microsoft YaHei"}.w{padding:12px}
.x{border-radius:6px;padding:9px 14px;margin:0 0 8px;display:inline-block}"""
ban_body = '<div class="w">' + "".join(f'<div><div class="x" style="background:{b};color:{f}">{e(s)}</div></div>' for b, f, s in banners) + "</div>"
page("10_colored_14", 480, 300, ban_body, ban_css, [s for _, _, s in banners])

# 11 低对比小字（12px #999）
low = [
    "3 分钟前 · 来自 iPhone 客户端",
    "已读 2 人，未读 15 人",
    "本条内容由用户上传，仅供参考，不代表平台观点",
    "共 1,024 条评论 · 按热度排序",
    "浙ICP备2026012345号-1",
]
low_css = """body{background:#fff;font:12px/1.9 "Microsoft YaHei";color:#999}.w{padding:10px 14px}"""
page("11_lowcontrast_12", 360, 140, '<div class="w">' + "".join(f"<div>{e(s)}</div>" for s in low) + "</div>", low_css, low)

# 12 大标题 + 小字说明
head = [
    "年度账单出炉",
    "2026 年你一共记录了 4,382 条剪贴板",
    "最常用的时段是工作日上午 10 点到 11 点，平均每天截图 6.4 次。",
    "最常翻译的语言：英语（87%）、日语（9%）、韩语（4%）",
]
head_css = """body{background:linear-gradient(135deg,#fdf2f8,#eef2ff);font:"Microsoft YaHei";color:#1f2937}.w{padding:22px 26px}
h1{font:bold 30px "Microsoft YaHei";margin:0 0 10px}.s{font:15px "Microsoft YaHei";color:#db2777;margin:0 0 14px}.p{font:13px/1.8 "Microsoft YaHei";color:#4b5563}"""
head_body = (f'<div class="w"><h1>{e(head[0])}</h1><div class="s">{e(head[1])}</div>'
             + "".join(f'<div class="p">{e(s)}</div>' for s in head[2:]) + "</div>")
page("12_headings", 560, 220, head_body, head_css, head)

io.open(os.path.join(OUT, "gt_html.json"), "w", encoding="utf-8").write(json.dumps(cases, ensure_ascii=False, indent=1))
print(len(cases), "html cases")
