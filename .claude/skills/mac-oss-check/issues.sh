#!/bin/bash
# 把一族对标项目的 issue 和 PR（标题 + 正文开头）存到本机再搜，只读 GitHub，要 gh 登录过。
# 用法：issues.sh <族名 | owner/repo> [正则]
#   issues.sh dock                      列讨论最多的 60 条
#   issues.sh dock 'sleep|wake|restart' 在标题和正文里搜，合并了的 PR 排在前面（看得到根因和修法）
# 族名和仓库在同目录 rule.md 的「项目表」；缓存在 macos/build/oss-issues/（不进仓库），满一天重拉。
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
cache=$(cd "$here/../../.." && pwd)/macos/build/oss-issues
[ $# -ge 1 ] || { sed -n '2,6p' "$0"; exit 64; }

if [[ $1 == */* ]]; then
  repos=$1
else
  repos=$(grep -E "^\| \`$1\` \|" "$here/rule.md" | grep -oE '`[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+`' | tr -d '`') ||
    { echo "rule.md 的项目表里没有「$1」" >&2; exit 65; }
fi
mkdir -p "$cache"

fetch() {
  local out="$cache/${1/\//__}.jsonl" dir q p ok=1 pages=()
  [ -n "$(find "$out" -mtime -1 2>/dev/null)" ] && return
  dir=$(mktemp -d "$cache/.tmp.XXXXXX")
  # ponytail: 只拿讨论最多的 400 条和最近动过的 300 条；要更早的直接用 gh issue list --search
  for q in comments:1 comments:2 comments:3 comments:4 updated:1 updated:2 updated:3; do
    gh api "repos/$1/issues?state=all&per_page=100&direction=desc&sort=${q%:*}&page=${q#*:}" --jq '
      .[] | {n: .number, u: .html_url, s: .state, c: .comments, at: .updated_at[0:10], t: .title,
        k: (if .pull_request then (if .pull_request.merged_at then "0合并" else "2PR" end) else "1issue" end),
        b: ((.body // "")[0:1800])}' >"$dir/$q" &
    pages+=($!)
  done
  for p in "${pages[@]}"; do wait "$p" || ok=0; done
  # 有一页没拉下来就不存：缺了一截的缓存会被当成「没人报过」
  if [ $ok = 1 ]; then cat "$dir"/* | jq -cs 'unique_by(.n)[]' >"$dir/all" && mv "$dir/all" "$out"; fi
  rm -rf "$dir"
  [ $ok = 1 ] || { echo "拉不下来：$1" >&2; return 1; }
}

pids=()
for r in $repos; do fetch "$r" & pids+=($!); done
failed=0
for p in "${pids[@]}"; do wait "$p" || failed=1; done

for r in $repos; do
  f="$cache/${r/\//__}.jsonl"
  [ -f "$f" ] || continue
  echo "== $r"
  jq -rs --arg q "${2:-}" '
    map(select($q == "" or ((.t + "\n" + .b) | test($q; "i"))))
    | (if $q == "" then sort_by(-.c) else sort_by([.k, -.c]) end)
    | .[0:60][] | [.k[1:], .s, "\(.c) 条评论", .at, .t, .u] | @tsv' "$f"
done
exit $failed
