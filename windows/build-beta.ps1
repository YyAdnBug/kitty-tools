# 发一版测试版（抢先体验 = 测试版频道，PLAN-v58，照 mac macos/build-beta.sh；App 那边的规则在 KittyTools.Core/UpdateReleases.cs 文件头）：
#   带 -Beta 调 build-release.ps1 编、自检、打包（x64 和 ARM64 各一个 zip、一个安装程序），拼好测试版清单 windows-beta.json 和发布页上的
#   说明；带 -Publish 时再把它们覆盖到 GitHub 上固定标签 windows-beta 的 release（预发布、不标 latest；第一次没有就建）。
#   一天发几版都行：构建号是打包时的 UTC 时刻「年月日.时分」，开着抢先体验的 App 4 小时内收到（点「检查更新」马上收到），
#   同一分钟里只能发一版。
# 用法（仓库根目录；没有 PowerShell 7 就换成 powershell -ExecutionPolicy Bypass -File）：
#   pwsh windows/build-beta.ps1            只看不传：编完、拼好清单和说明就停，要传的在 windows/build/beta/
#   pwsh windows/build-beta.ps1 -Publish   从头编一遍再传（**发之前先问用户**；要装好 gh 并登录过）
# 版本号就用 Directory.Build.props 的 Version，不用改、不用写 changelog.json；提示、关于页那句「改了什么」是上一版测试版以来 feat / ui /
#   perf / fix 提交的标题，按这个顺序排（新功能在前；App 里只露前面一截），同类里新的在前（拿线上清单里记的 commit 当起点，没有就从最近的
#   windows-v* 标签起）——所以提交标题要写成用户看得懂的话。
# 正式版照旧跑 build-release.ps1、手动发，和这里互不影响。测试版没有「转正」：照常发同号的正式版就行，它构建号更大，测试版用户自动更新到
#   正式版。
# 要求：工作区干净（测试版要说得清是哪个提交）。GitCode 不跟（国内打不开 GitHub 的人收不到测试版），也不签名：测试版清单只在 GitHub 上。
# pdb 只留最近这一版的（build/beta/pdb/）：要解析更早一版测试版的崩溃，按那一版发布说明里的提交重编。
#
# 从 0.6.0 过来：0.6.0 开着抢先体验时读的是发布列表里 windows-v* 的预发布，不认识 windows-beta，收不到这里发的；它照常收到 0.7.0 正式版，
#   更新上来就在测试版频道里了（开关留着）。一定要让他们在 0.7.0 正式版之前就试上，另外发**一次**老式的预发布把人接过来：同样两个 zip 改名成
#   KittyTools-0.7.0-beta.1-windows-<x64|arm64>.zip，各带一个 .sha256（里面写的文件名跟着改，0.6.0 按名字找那一行），
#   gh release create windows-v0.7.0-beta.1 --prerelease --latest=false …，不传任何清单；以后都从这里发。
[CmdletBinding()]
param(
    # 传到 GitHub；不带就是只看不传
    [switch]$Publish
)

$ErrorActionPreference = 'Stop'
# git、curl 写的是 UTF-8，Windows PowerShell 默认按系统代码页读，中文会乱
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$stage = Join-Path $root 'build/beta'
$repo = 'YyAdnBug/kitty-tools'
$tag = 'windows-beta'
$manifestName = 'windows-beta.json'
$releases = "https://github.com/$repo/releases"
$manifestUrl = "$releases/download/$tag/$manifestName"

# 编一遍要十来分钟，缺东西先说
if ($Publish -and -not (Get-Command gh -ErrorAction SilentlyContinue)) {
    throw '找不到 gh（GitHub CLI）：先装好并 gh auth login，或者不带 -Publish 只看不传'
}

$dirty = & git -C $root status --porcelain
if ($LASTEXITCODE -ne 0) {
    throw 'git status 没跑成：要在仓库里跑'
}

if ($dirty) {
    throw '工作区有没提交的改动：先提交，测试版要说得清是哪个提交'
}

$commit = & git -C $root rev-parse HEAD
if (-not (& git -C $root branch -r --contains $commit)) {
    Write-Host "提醒：$commit 还没推到远端（发布页上点不到这个提交）"
}

# 线上现在那一版（第一次发时没有，读不到也当没有）
$live = $null
$liveText = (& curl.exe -fsL $manifestUrl) -join "`n"
if ($LASTEXITCODE -eq 0 -and $liveText) {
    $live = $liveText | ConvertFrom-Json
}

# 构建号定长，按字符串比就是按时间比
$build = [DateTime]::UtcNow.ToString('yyyyMMdd.HHmm', [System.Globalization.CultureInfo]::InvariantCulture)
if ($live.build -and [string]::CompareOrdinal($build, [string]$live.build) -le 0) {
    throw "线上测试版的构建号是 $($live.build)，不比它新（同一分钟里发过一版？）：等一分钟再发"
}

# 改了什么：上一版测试版（或最近的正式版）以来给用户看的提交标题，去掉「type(win): 」，按 feat、ui、perf、fix 排
$from = $null
$since = '最近的提交'
if ($live.commit -cmatch '^[0-9a-f]{40}$') {
    & git -C $root cat-file -e "$($live.commit)^{commit}"
    if ($LASTEXITCODE -eq 0) {
        $from = $live.commit
        $since = '上一版测试版以来'
    }
}

if (-not $from) {
    $from = & git -C $root describe --tags --abbrev=0 --match 'windows-v*'
    if ($from) {
        $since = $from.Substring('windows-v'.Length) + ' 以来'
    }
}

$range = @()
if ($from) {
    $range = "$from..HEAD"
}

# 上限只防「没有起点」时把整个历史倒出来：一轮正式版之间有上百个提交
$log = @(& git -C $root log --no-merges -n 300 '--format=%s' $range)
if ($from) {
    # 起点里已经有同名提交的不算（同一个改动搬到另一条分支再合回来是新的提交号、同一个标题）
    $known = @(& git -C $root log --no-merges -n 3000 '--format=%s' $from)
    $log = @($log | Where-Object { $known -cnotcontains $_ })
}

# 末尾写给自己看的括号（没编译、哪一版方案）不给用户看
$titles = @(foreach ($type in 'feat', 'ui', 'perf', 'fix') {
        $log | Where-Object { $_ -cmatch "^$type(\([^)]*\))?: " } |
            ForEach-Object { $_ -creplace '^[a-z]+(\([^)]*\))?: ', '' -creplace '（[^（）]*(没编译|PLAN-)[^（）]*）$', '' }
    })
# 一句话（用「；」接起来）：App 里只露前面一截，全部在发布页
$summary = $titles -join '；'

& (Join-Path $root 'build-release.ps1') -Beta -BuildNumber $build

$manifestPath = Join-Path $stage $manifestName
$manifest = Get-Content $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
$version = $manifest.version
$packages = @(foreach ($arch in 'x64', 'arm64') {
        $name = "KittyTools-beta-windows-$arch"
        if ($manifest.$arch.url -cne "$releases/download/$tag/$name.zip") {
            throw "清单里 $arch 的下载地址和要传的文件名对不上"
        }

        foreach ($file in "$name.zip", "$name.zip.sha256", "$name-setup.exe", "$name-setup.exe.sha256") {
            (Get-Item (Join-Path $stage $file)).FullName
        }
    })
$manifest | Add-Member -NotePropertyName summary -NotePropertyValue $summary
$manifest | Add-Member -NotePropertyName commit -NotePropertyValue $commit
[System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 4), [System.Text.UTF8Encoding]::new($false))

$notes = @("测试版 $version ($build) · 提交 $($commit.Substring(0, 8))", '')
if ($titles) {
    $notes += "这一版的改动（$($since)）："
    $notes += ''
    $notes += $titles | ForEach-Object { "- $_" }
}
else {
    $notes += '这一版没有新的功能改动。'
}

$notes += @(
    ''
    '在 设置 › 关于 打开「抢先体验」的 Kitty Tools 会自动收到测试版（4 小时查一次，点「检查更新」马上查）；关掉后停在这一版，等更新的正式版出来自动更新到正式版。测试版可能不稳定。第一次安装和正式版一样：下载 KittyTools-beta-windows-x64-setup.exe（ARM64 的电脑下载 arm64 那个）双击，出现「Windows 已保护你的电脑」时点「更多信息」→「仍要运行」。'
    ''
    '---'
    ''
    "Beta $version ($build). Turn on Early Access in Kitty Tools › Settings › About to get beta builds automatically (checked every 4 hours, or click Check for Updates). Turn it off to stay on this build until a newer official release arrives. Betas may be unstable. First install works like the official release: download KittyTools-beta-windows-x64-setup.exe (arm64 on ARM PCs), run it, and choose More info › Run anyway if Windows shows a warning."
)
$notesPath = Join-Path $stage 'notes.md'
[System.IO.File]::WriteAllText($notesPath, ($notes -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))

Write-Host ''
Write-Host "测试版 $version ($build)：$summary"
if (-not $Publish) {
    Write-Host "只看不传。要传的在 $stage（说明是 notes.md），用户点头后带 -Publish 再跑一遍"
    return
}

function Invoke-Gh([string[]]$Arguments) {
    & gh $Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "gh $($Arguments[0]) $($Arguments[1]) 失败（exit $LASTEXITCODE）"
    }
}

& gh release view $tag -R $repo | Out-Null
if ($LASTEXITCODE -ne 0) {
    Invoke-Gh @('release', 'create', $tag, '-R', $repo, '--prerelease', '--latest=false', '--target', 'windows',
        '--title', 'Kitty Tools Windows 测试版', '--notes-file', $notesPath)
}

# 包先到，清单最后换：App 读到新清单时它指着的包已经在了
Invoke-Gh (@('release', 'upload', $tag, '-R', $repo, '--clobber') + $packages)
Invoke-Gh @('release', 'upload', $tag, '-R', $repo, '--clobber', $manifestPath)
Invoke-Gh @('release', 'edit', $tag, '-R', $repo, '--prerelease', '--latest=false', '--notes-file', $notesPath)

# 核一遍（GitHub 的下载地址前面有缓存，刚传完可能还是上一版：过一会儿再看）
$online = (& curl.exe -fsL $manifestUrl) -join "`n"
if ($LASTEXITCODE -ne 0 -or ($online | ConvertFrom-Json).build -cne $build) {
    Write-Host "提醒：线上的清单还不是这一版，可能还在缓存里，稍后再看：curl.exe -fsSL $manifestUrl"
}

foreach ($arch in 'x64', 'arm64') {
    & curl.exe -fsIL ($manifest.$arch.url) | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "$arch 的包现在下载不到：$($manifest.$arch.url)"
    }
}

Write-Host "已发：$releases/tag/$tag"
