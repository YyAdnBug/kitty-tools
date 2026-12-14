#!/usr/bin/env bash
# 正式版发完后，按 GitHub 上两份 DMG 的摘要更新 tap 仓库 YyAdnBug/homebrew-kitty-tools 的 Homebrew Cask。
# macos/publish-homebrew.sh macos-v0.10.7 [--publish]；默认只预览，不切分支。
set -euo pipefail

repo=YyAdnBug/kitty-tools
tap=YyAdnBug/homebrew-kitty-tools
path=Casks/kitty-tools.rb
tag=${1:-}
if [[ ! $tag =~ ^macos-v[0-9]+\.[0-9]+\.[0-9]+$ ]] ||
   [[ $# != 1 && ! ( $# == 2 && $2 == --publish ) ]]; then
  printf '用法：%s macos-v<版本> [--publish]\n' "$0" >&2
  exit 1
fi
version=${tag#macos-v}

# 只认标为 latest 的 macOS 正式版，避免误发预发布、Windows 版或旧版本。
release=$(gh api "repos/$repo/releases/latest")
jq -e --arg tag "$tag" '.tag_name == $tag and .draft == false and .prerelease == false' \
  <<<"$release" >/dev/null || { printf '%s 不是当前正式版\n' "$tag" >&2; exit 1; }

digest() {
  jq -er --arg name "Kitty.Tools_${version}_$1.dmg" '
    [.assets[] | select(.name == $name and .state == "uploaded")] |
    if length == 1 and (.[0].digest // "" | test("^sha256:[0-9a-f]{64}$"))
    then .[0].digest | ltrimstr("sha256:")
    else error("缺少唯一且带 SHA256 的附件：" + $name) end
  ' <<<"$release"
}
arm=$(digest arm64)
intel=$(digest x86_64)

# 只替换版本和两个摘要；格式变了就停，不能把维护者改过的其他内容盖掉。
file=$(gh api "repos/$tap/contents/$path?ref=main")
sha=$(jq -er '.sha | select(length > 0)' <<<"$file")
old=$(jq -er '.content | gsub("\n"; "") | @base64d' <<<"$file")
new=$(jq -nr --arg old "$old" --arg version "$version" --arg arm "$arm" --arg intel "$intel" '
  def numbers: split(".") | map(tonumber);
  def line($pattern):
    [keys[] as $n | select(.[$n] | test($pattern)) | $n] |
    if length != 1 then error("Cask 格式有变，请人工检查：" + $pattern) else .[0] end;
  $old | split("\n") |
  line("^  version \"[0-9]+\\.[0-9]+\\.[0-9]+\"$") as $v |
  line("^  sha256 arm: +\"[0-9a-f]{64}\",$") as $a |
  line("^ +intel: +\"[0-9a-f]{64}\"$") as $i |
  (.[$v] | split("\"")[1]) as $current |
  if ($current | numbers) > ($version | numbers) then error("不能回退版本") end |
  .[$v] = "  version \"\($version)\"" |
  .[$a] |= sub("[0-9a-f]{64}"; $arm) |
  .[$i] |= sub("[0-9a-f]{64}"; $intel) |
  join("\n") |
  if $current == $version and . != $old then error("同版本摘要有变，请核对附件") end
')
if [[ $new == "$old" ]]; then
  printf '%s 已是 %s，无需更新\n' "$path" "$version"
  exit 0
fi
diff -u <(printf '%s\n' "$old") <(printf '%s\n' "$new") || [[ $? == 1 ]]
[[ ${2:-} == --publish ]] || exit 0

# 带上读到的文件 SHA；其他人先更新了文件时 GitHub 会拒绝写入。
jq -n --arg sha "$sha" --arg content "$new" --arg version "$version" '
  {branch: "main", sha: $sha, content: (($content + "\n") | @base64),
   message: ("build: 更新 Homebrew Cask 到 " + $version)}
' | gh api --method PUT "repos/$tap/contents/$path" --input - --jq .commit.html_url
