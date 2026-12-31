#!/usr/bin/env bash
# 发一版测试版（抢先体验 = 测试版频道，见 KittyTools/App/Updater.swift 文件头；2026-12-17，照 Sparkle 的频道做法）：
#   BETA=1 调 build-dmg.sh 编、签、自检、打包，再把 DMG、更新包和测试版清单 macos-beta.json 覆盖到 GitHub 上固定标签
#   macos-beta 的 release（预发布、不标 latest；第一次没有就建）。一天发几版都行：构建号是打包时的 UTC 时刻「年月日.时分」，
#   开着抢先体验的 App 4 小时内收到（点「检查更新」马上收到），同一分钟里只能发一版。
# 版本号就用 Base.xcconfig 的 MARKETING_VERSION，不用改、不用写 changelog.json；岛上、关于页那句「改了什么」是上一版测试版
#   以来 feat / ui / perf / fix 提交的标题，按这个顺序排（新功能在前；App 里只显示前 160 字），同类里新的在前
#   （拿线上清单里记的 commit 当起点，没有就从最近的 macos-v* 标签起）。
# 正式版照旧 build-dmg.sh + 手动 gh release create，和这里互不影响。测试版没有「转正」：照常发同号的正式版就行，它构建号更大，
#   测试版用户自动回到正式版。
# 要求：工作区干净（测试版要说得清是哪个提交）；只出 arm64（Intel 不收测试版）；GitCode 不跟（国内打不开 GitHub 的人收不到）。
# DRY_RUN=1：编完、打好包、拼好清单和说明就停，不传（产物在 macos/build/beta/）。
set -euo pipefail
M="$(cd "$(dirname "$0")" && pwd)"; OUT="$M/build"; STAGE="$OUT/beta"
REPO=YyAdnBug/kitty-tools; TAG=macos-beta; REL="https://github.com/$REPO/releases"
[[ -z "$(git -C "$M" status --porcelain)" ]] || { echo "工作区有没提交的改动：先提交，测试版要说得清是哪个提交"; exit 1; }
COMMIT=$(git -C "$M" rev-parse HEAD)
git -C "$M" branch -r --contains "$COMMIT" | grep -q . || echo "提醒：$COMMIT 还没推到远端（发布页上点不到这个提交）"

# 线上现在那一版（第一次发时没有）
LIVE=$(curl -fsSL "$REL/download/$TAG/macos-beta.json" 2>/dev/null || true)
LIVE_BUILD=$(jq -r '.build // empty' <<<"$LIVE" 2>/dev/null || true)
LIVE_COMMIT=$(jq -r '.commit // empty' <<<"$LIVE" 2>/dev/null || true)
BUILD=$(date -u +%Y%m%d.%H%M)
# 构建号定长，按字符串比就是按时间比
[[ -z "$LIVE_BUILD" || "$BUILD" > "$LIVE_BUILD" ]] \
  || { echo "线上测试版的构建号是 $LIVE_BUILD，不比它新（同一分钟里发过一版？）：等一分钟再发"; exit 1; }

# 改了什么：上一版测试版（或最近的正式版）以来给用户看的提交标题，去掉「type: 」，按 feat、ui、perf、fix 排
if [[ -n "$LIVE_COMMIT" ]] && git -C "$M" cat-file -e "$LIVE_COMMIT^{commit}" 2>/dev/null; then
  FROM="$LIVE_COMMIT" && SINCE="上一版测试版以来"
else
  FROM=$(git -C "$M" describe --tags --abbrev=0 --match 'macos-v*' 2>/dev/null || true)
  SINCE="${FROM:+${FROM#macos-v} 以来}"
fi
# 上限只防「没有起点」时把整个历史倒出来：一轮正式版之间有上百个提交（0.11.0 → 0.11.1 的第二版测试版前就有 85 个），50 条会漏掉一半
# 只改了单测的提交不算：用户看不到（2026-12-31「启动器点击测试的固定等待…」）
LOG=$(git -C "$M" log --no-merges --full-history -n 300 --format=%s ${FROM:+"$FROM..HEAD"} -- . ':!KittyToolsTests')
# 起点里已经有同名提交的不算（同一个改动搬到另一条分支再合回来是新的提交号、同一个标题，2026-12-20 菜单栏系统图标）
if [[ -n "$FROM" ]]; then
  LOG=$(grep -vxF -f <(git -C "$M" log --no-merges -n 3000 --format=%s "$FROM") <<<"$LOG" || true)
fi
TITLES=$(for TYPE in feat ui perf fix; do
  grep -E "^$TYPE(\([^)]*\))?: " <<<"$LOG" | sed -E 's/^[a-z]+(\([^)]*\))?: //' || true
done)
# 一句话（用「；」接起来）：App 只显示第一句、截到 160 字，全部在发布页
SUMMARY=$(awk 'BEGIN { ORS = "" } NR > 1 { print "；" } { print }' <<<"$TITLES")

BETA=1 BUILD="$BUILD" "$M/build-dmg.sh"
APP=$(ls -d "$OUT"/KittyTools.xcarchive/Products/Applications/*.app)
NAME=$(basename "$APP" .app)
VERSION=$(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' "$APP/Contents/Info.plist")
# 传上去的名字先换成 GitHub 会改成的样子（空格 → 「.」），覆盖时才认得出是同一个附件
rm -rf "$STAGE" && mkdir -p "$STAGE"
DMG="$STAGE/${NAME// /.}_beta_arm64.dmg" && ZIP="$STAGE/${NAME// /.}_beta_arm64.zip"
cp "$OUT/${NAME}_beta_arm64.dmg" "$DMG" && cp "$OUT/${NAME}_beta_arm64.zip" "$ZIP"
MANIFEST="$STAGE/macos-beta.json"
jq --arg summary "$SUMMARY" --arg commit "$COMMIT" '. + {summary: $summary, commit: $commit}' \
  "$OUT/macos-beta.json" > "$MANIFEST"
[[ "$(jq -r .url "$MANIFEST")" == "$REL/download/$TAG/$(basename "$ZIP")" ]] \
  || { echo "清单里的下载地址和要传的文件名对不上"; exit 1; }

NOTES="$STAGE/notes.md"
{
  echo "测试版 $VERSION ($BUILD) · 提交 ${COMMIT:0:8}"
  echo
  if [[ -n "$TITLES" ]]; then
    echo "这一版的改动（${SINCE:-最近的提交}）："
    echo
    sed 's/^/- /' <<<"$TITLES"
  else
    echo "这一版没有新的功能改动。"
  fi
  cat <<NOTES

在 设置 › 关于 打开「抢先体验」的 Kitty Tools 会自动收到测试版（4 小时查一次，点「检查更新」马上查）；关掉后停在这一版，等更新的正式版出来自动回到正式版。测试版可能不稳定。第一次安装和正式版一样：打开 DMG 拖进「应用程序」，到「系统设置 › 隐私与安全性」点「仍要打开」。

---

Beta $VERSION ($BUILD). Turn on Early Access in Kitty Tools › Settings › About to get beta builds automatically (checked every 4 hours, or click Check for Updates). Turn it off to stay on this build until a newer official release arrives. Betas may be unstable. First install works like the official release: open the DMG, drag the app into Applications, then click “Open Anyway” in System Settings › Privacy & Security.
NOTES
} > "$NOTES"

echo "测试版 $VERSION ($BUILD)：$SUMMARY"
if [[ "${DRY_RUN:-0}" == 1 ]]; then
  echo "DRY_RUN：没传。要传的在 $STAGE"
  exit 0
fi

gh release view "$TAG" -R "$REPO" >/dev/null 2>&1 \
  || gh release create "$TAG" -R "$REPO" --prerelease --latest=false --target macos \
    --title "Kitty Tools 测试版" --notes-file "$NOTES"
# 包先到，清单最后换：App 读到新清单时它指着的包已经在了
gh release upload "$TAG" -R "$REPO" "$DMG" "$ZIP" --clobber
gh release upload "$TAG" -R "$REPO" "$MANIFEST" --clobber
# 标签挪到这一版的提交（2026-12-31）：发布页按标签指着的提交的日期排，不挪的话测试版一直停在第一次发的那天、沉到后面，
# 附的源码包也是旧的。提交还没推上去时挪不了，不耽误发
gh api -X PATCH "repos/$REPO/git/refs/tags/$TAG" -f sha="$COMMIT" -F force=true >/dev/null \
  || echo "提醒：标签 $TAG 没挪到 ${COMMIT:0:8}（还没推上去？），发布页上会排在后面"
gh release edit "$TAG" -R "$REPO" --prerelease --latest=false --notes-file "$NOTES"
# 核一遍（GitHub 的下载地址前面有缓存，刚传完可能还是上一版：过一会儿再跑这两条）
ONLINE=$(curl -fsSL "$REL/download/$TAG/macos-beta.json" | jq -r .build || true)
[[ "$ONLINE" == "$BUILD" ]] || echo "提醒：线上清单的构建号现在是「$ONLINE」，可能还在缓存里，稍后再看：curl -fsSL $REL/download/$TAG/macos-beta.json"
curl -fsIL "$(jq -r .url "$MANIFEST")" >/dev/null && echo "已发：$REL/tag/$TAG"
