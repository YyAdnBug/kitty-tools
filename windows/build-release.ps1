# Kitty Tools Windows 发布脚本：AOT 发布 x64 + ARM64，打 zip，生成发布说明。
# 每个架构出三样（PLAN-setup S1）：
#   KittyTools-<版本>-windows-<x64|arm64>.zip（+ .sha256）       程序内更新用，也能手动解压
#   KittyTools-<版本>-windows-<x64|arm64>-setup.exe（+ .sha256） 安装程序：Inno Setup 7 编的（installer/KittyTools.iss，PLAN-setup-inno）
#   windows-update.json                                          更新清单（PLAN-v18 L12，两个架构合一份：版本号、构建号、发布页、各自的 zip 地址 / sha256 / 大小）
# 不调用 gh，不自动上传；发布前先问用户，release 一律 --latest=false。
#
# 更新清单（PLAN-v18 L12 ②，issue #12）：App 先读 https://github.com/YyAdnBug/kitty-tools/releases/download/windows-update/windows-update.json
# （静态文件，不走 API、不受没登录时每个 IP 每小时 60 次的限制），读不到再读 API 的发布列表。不能照 mac 用 releases/latest（latest 永远是
# mac 版），所以挂在一个固定的**预发布** release「windows-update」上（只放这一个附件；网站和 mac 的检查都不认预发布）。
# **格式发布后只加新键**（已装的版本会读它，Core/UpdateManifest.cs）；要改已有键的意思就换文件名、旧名字的照发。发布时（用户点头后）多两步：
#   第一次：gh release create windows-update --prerelease --latest=false --title "Windows 更新清单" --notes "App 内更新读的清单，别删"
#   以后每版（windows-v<版本> 的 release 和它的 zip 都传完之后）：gh release upload windows-update windows-update.json --clobber
#   传完核一遍（两条都要 200）：
#     curl -fsSL https://github.com/YyAdnBug/kitty-tools/releases/download/windows-update/windows-update.json
#     curl -fsIL https://github.com/YyAdnBug/kitty-tools/releases/download/windows-v<版本>/KittyTools-<版本>-windows-x64.zip
#   核过之后在 Mac 上跑 macos 分支的 macos/publish-gitcode.sh windows-v<版本>（PLAN-gitcode.md）：把这个 release 原样搬到 GitCode 镜像
#   （国内打不开 GitHub），换上 GitCode 的清单（地址换成 GitCode 的，并用 sign-manifest.swift 签名 → windows-update.json.sig）。
#   上传 GitHub 时文件名别改：两边的下载地址只差前缀，App 换站（UpdateTrust.Mirror）靠这一点。
#
# 构建号（PLAN-v58，同 mac build-dmg.sh）：每次打包取打包时的 UTC 时刻「年月日.时分」，两个架构同一个，写进 KittyTools.exe 的
# ProductVersion（0.7.0+20261217.0630）和清单的 build。App 按「版本号，一样再比构建号」认新旧；清单带着构建号时，下好的包两样都要对上。
#
# 测试版（抢先体验 = 测试版频道，PLAN-v58，照 mac build-beta.sh）：不走上面的发布步骤，跑 windows/build-beta.ps1——它带 -Beta 调这个脚本：
#   ProductVersion 末尾多一段「.beta」、不查 changelog.json、文件名固定叫 KittyTools-beta-windows-<x64|arm64>、写测试版清单
#   windows-beta.json（指到固定标签 windows-beta 的 release）、不写发布说明，产物在 build/beta/，再由它传上去。
#   测试版没有「转正」：照常发同号的正式版，它打包得晚、构建号更大，测试版用户自动更新到正式版。
#   不再发「预发布转正式版」那种 windows-v0.7.0-beta.1（PLAN-v35 D5 的做法）。
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    # 测试版：只有 build-beta.ps1 带
    [switch]$Beta,
    # 构建号：打包时的 UTC 时刻，定长，按字符串比就是按时间比
    [string]$BuildNumber = ([DateTime]::UtcNow.ToString('yyyyMMdd.HHmm', [System.Globalization.CultureInfo]::InvariantCulture))
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$props = [xml](Get-Content (Join-Path $root 'Directory.Build.props'))
$version = $props.Project.PropertyGroup.Version
if ([string]::IsNullOrWhiteSpace($version)) {
    throw 'Directory.Build.props 里没有 Version'
}

# 文件名、标签、清单：正式版带版本号；测试版固定（每版覆盖同一个附件）。名字和 Core/UpdateManifest.cs 的一样，单测比对
$informational = "$version+$BuildNumber"
$stem = "KittyTools-$version"
$tag = "windows-v$version"
$manifestName = 'windows-update.json'
if ($Beta) {
    $informational += '.beta'
    $stem = 'KittyTools-beta'
    $tag = 'windows-beta'
    $manifestName = 'windows-beta.json'
}

$changelogPath = Join-Path $root 'KittyTools/Resources/changelog.json'
if (-not (Test-Path $changelogPath)) {
    throw "找不到 $changelogPath"
}

$changelog = Get-Content $changelogPath -Raw -Encoding UTF8 | ConvertFrom-Json
$entry = $changelog.entries | Where-Object { $_.version -eq $version } | Select-Object -First 1
# 测试版不查更新日志：「改了什么」由 build-beta.ps1 从提交标题拼
if (-not $entry -and -not $Beta) {
    throw "changelog.json 里没有 $version 的条目，先补更新日志"
}

# 更新清单、发布说明都要英文（PLAN-v45 R243：英文界面只读 summaryEn，缺了就什么都不显示；同 mac build-dmg.sh 缺英文中止）
if (-not $Beta -and [string]::IsNullOrWhiteSpace([string]$entry.summaryEn)) {
    throw "changelog.json 里 $version 没有 summaryEn（英文摘要），先补上"
}

$untranslated = @($entry.items | Where-Object { -not $_.textEn -or ($_.scope -and -not $_.scopeEn) })
if (-not $Beta -and $untranslated.Count -gt 0) {
    throw "changelog.json 里 $version 有 $($untranslated.Count) 条缺英文（textEn，写了 scope 的还要 scopeEn），第一条：$($untranslated[0].text)"
}

$build = Join-Path $root 'build'
$outRoot = Join-Path $build "release/$version"
if ($Beta) {
    $outRoot = Join-Path $build 'beta'
}

New-Item -ItemType Directory -Force $outRoot | Out-Null

$targets = @(
    @{ Rid = 'win-x64'; Platform = 'x64'; Label = 'x64' },
    @{ Rid = 'win-arm64'; Platform = 'ARM64'; Label = 'arm64' }
)

# 发布说明（同 mac build-dmg.sh）：中文在前、英文在后，各是摘要 + 更新内容 + 安装，中间一条分隔线；写了范围的条目是「- 范围：正文」。
# PowerShell 把弯引号也当引号：英文里有 ’ 的那几行用双引号括，有 “ ” 的用单引号括
$notes = @(
    $entry.summary
    ''
    '## 更新内容'
    ''
    foreach ($item in $entry.items) {
        if ($item.scope) { "- $($item.scope)：$($item.text)" } else { "- $($item.text)" }
    }
    ''
    '## 安装'
    ''
    "Windows 11，或者 Windows 10 2004 及以上。一般的电脑下载 ``KittyTools-$version-windows-x64-setup.exe``，ARM64 的电脑下载 ``KittyTools-$version-windows-arm64-setup.exe``（``.sha256`` 是校验用的，不用下载）。"
    ''
    '1. 双击下载的安装程序。'
    '2. 出现「Windows 已保护你的电脑」时点「更多信息」→「仍要运行」（安装程序没有代码签名）。'
    '3. 默认装到 `%LOCALAPPDATA%\Programs\Kitty Tools`，不需要管理员权限。'
    ''
    '**只有第一次安装需要上面的放行步骤**：之后的新版本在程序里更新（托盘菜单或 设置 › 关于）。'
    ''
    '不想安装：下载 `.zip` 解压到任意位置，双击 `KittyTools.exe`。卸载：系统的 设置 › 应用 › 已安装的应用 › Kitty Tools › 卸载。'
    ''
    '---'
    ''
    $entry.summaryEn
    ''
    "## What’s New"
    ''
    foreach ($item in $entry.items) {
        if ($item.scope) { "- $($item.scopeEn): $($item.textEn)" } else { "- $($item.textEn)" }
    }
    ''
    '## Installation'
    ''
    "Requires Windows 11, or Windows 10 version 2004 or later. Most PCs need ``KittyTools-$version-windows-x64-setup.exe``; on an ARM64 PC download ``KittyTools-$version-windows-arm64-setup.exe`` (the ``.sha256`` files are checksums; you don’t need to download them)."
    ''
    '1. Double-click the installer you downloaded.'
    '2. If you see “Windows protected your PC”, click “More info”, then “Run anyway” (the installer is not code-signed).'
    '3. It installs to `%LOCALAPPDATA%\Programs\Kitty Tools` by default and needs no administrator rights.'
    ''
    '**Only the first install needs these steps**: later versions update inside the app (from the tray menu or Settings › About).'
    ''
    'To use it without installing, download the `.zip`, extract it anywhere, and double-click `KittyTools.exe`. To uninstall, open Windows Settings › Apps › Installed apps, find Kitty Tools, and choose Uninstall.'
) -join "`n"

$summary = @()
# 更新清单里各架构那一项（PLAN-v18 L12 ②）
$manifestAssets = [ordered]@{}
$releaseBase = 'https://github.com/YyAdnBug/kitty-tools/releases'
# 安装程序用 Inno Setup 7 编（用户 2026-10-27 同意的例外，只在打包时用、不进 App）。
$innoScript = Join-Path $root 'installer/KittyTools.iss'
$iscc = @(
    (Join-Path ${env:ProgramFiles} 'Inno Setup 7/ISCC.exe'),
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7/ISCC.exe'),
    (Join-Path ${env:LOCALAPPDATA} 'Programs/Inno Setup 7/ISCC.exe')
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) {
    throw '找不到 Inno Setup 7 的 ISCC.exe。先装：winget install --id JRSoftware.InnoSetup.7 -e（JRSoftware.InnoSetup 装的是 6.x）'
}

# 识字的模型（PLAN-v59）不进仓库，按固定版本号拉、核 SHA-256；已经有的跳过。两个架构用同一份。
# 随包的齐不齐（模型、字表、许可、onnxruntime.dll、VC++ 运行库）由 KittyTools.csproj 在发布时查，缺了发布就失败。
& (Join-Path $root 'tools/fetch-ocr-models.ps1')

foreach ($target in $targets) {
    $stage = Join-Path $outRoot $target.Label
    if (Test-Path $stage) {
        Remove-Item $stage -Recurse -Force
    }
    New-Item -ItemType Directory -Force "$stage/Kitty Tools" | Out-Null

    Write-Host "发布 $($target.Rid)..."
    & dotnet publish (Join-Path $root 'KittyTools/KittyTools.csproj') `
        -c $Configuration -r $target.Rid -p:Platform=$($target.Platform) `
        -p:PlatformTarget=$($target.Platform) -o "$stage/Kitty Tools" `
        "-p:InformationalVersion=$informational" -p:IncludeSourceRevisionInInformationalVersion=false
    if ($LASTEXITCODE -ne 0) {
        throw "$($target.Rid) 发布失败"
    }

    # 命令行小工具 kitty-ask.exe（PLAN-v67）：和主程序放在一起，两头互相核对位置
    & dotnet publish (Join-Path $root 'KittyTools.Ask/KittyTools.Ask.csproj') `
        -c $Configuration -r $target.Rid -o "$stage/Kitty Tools" `
        "-p:InformationalVersion=$informational" -p:IncludeSourceRevisionInInformationalVersion=false
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$stage/Kitty Tools/kitty-ask.exe")) {
        throw "$($target.Rid) 的 kitty-ask 发布失败"
    }

    # App 从这里读自己是哪一版、是不是测试版，更新时拿它核下好的包：对不上的包发出去谁都装不上
    $stamped = (Get-Item "$stage/Kitty Tools/KittyTools.exe").VersionInfo.ProductVersion
    if ($stamped -cne $informational) {
        throw "$($target.Rid) 的 KittyTools.exe 里写的是「$stamped」，不是「$informational」"
    }

    # Native AOT 的原生 pdb 单独放一份（同 mac 留 dSYM 的做法）：zip 里不放，以后用来解析崩溃转储。
    $pdbDir = Join-Path $outRoot "pdb/$($target.Label)"
    New-Item -ItemType Directory -Force $pdbDir | Out-Null
    Get-ChildItem "$stage/Kitty Tools" -Filter '*.pdb' -File | ForEach-Object {
        Move-Item $_.FullName (Join-Path $pdbDir $_.Name) -Force
    }

    # PLAN-v6 第 5 批：Windows App SDK 带了 80 多个语言文件夹（.mui），界面只有中文，只留中英文；
    # WinUI 自带控件（右键菜单等）回退到 en-us。
    $keep = @('en-us', 'en-US', 'zh-CN', 'zh-TW', 'zh-Hans', 'zh-Hant')
    Get-ChildItem "$stage/Kitty Tools" -Directory |
        Where-Object { $_.Name -match '^[a-z]{2,3}(-[A-Za-z]{4})?-[A-Za-z]{2,4}$' -and $_.Name -notin $keep } |
        Remove-Item -Recurse -Force

    # REVIEW R27（发布目录前 20 个逐个看）：WinUI 包带进来的 WebView2 加载器，我们不用 WebView2（0.91 MB）。
    # 删掉后 Release 快速内存探针把剪贴板、启动器、翻译、截图、钉图、设置、录屏都走了一遍。
    # Microsoft.UI.Xaml.Phone.dll 不能删（设置窗要用，删了打开就 0x8007007E）；.winmd 删了也能走完，但文件夹选择器等没走到，先留着。
    foreach ($name in 'Microsoft.Web.WebView2.Core.dll', 'WebView2Loader.dll') {
        Remove-Item (Join-Path "$stage/Kitty Tools" $name) -Force -ErrorAction SilentlyContinue
    }

    $zip = Join-Path $outRoot "$stem-windows-$($target.Label).zip"
    if (Test-Path $zip) {
        Remove-Item $zip -Force
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)

    # REVIEW R31：解压刚打好的 zip，跑一次 --smoke（设置七页 / 面板 / 翻译 / 截图 / 录音条）。
    # 0.7.0 曾经在设置窗一打开就崩、但单测和 AOT 都过；这一步专门挡住「编译过、界面打不开」。
    if ($target.Rid -eq 'win-x64') {
        $smokeRoot = Join-Path $build "smoke/$version-$($target.Label)"
        if (Test-Path $smokeRoot) {
            Remove-Item $smokeRoot -Recurse -Force
        }

        New-Item -ItemType Directory -Force $smokeRoot | Out-Null
        [System.IO.Compression.ZipFile]::ExtractToDirectory($zip, $smokeRoot)
        $smokeExe = Join-Path $smokeRoot 'Kitty Tools/KittyTools.exe'
        $previousProfile = $env:KITTY_PROBE_PROFILE
        $env:KITTY_PROBE_PROFILE = 'smoke'
        # R69：每次都是新档，--smoke 顺带查新装时欢迎引导确实弹出来（exit 3 = 没弹），
        # 和随包的识字真认得出字（exit 6 = 模型、DLL 或 VC++ 运行库不对，PLAN-v59）。
        $smokeData = Join-Path $env:LOCALAPPDATA 'KittyTools.Probe.smoke'
        if (Test-Path $smokeData) {
            Remove-Item $smokeData -Recurse -Force
        }
        try {
            $smoke = Start-Process -FilePath $smokeExe -ArgumentList '--smoke' -PassThru -Wait
            if ($smoke.ExitCode -ne 0) {
                throw "发布包 --smoke 失败（exit $($smoke.ExitCode)），产物删掉"
            }
        }
        finally {
            $env:KITTY_PROBE_PROFILE = $previousProfile
            Remove-Item $smokeRoot -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    $files = Get-ChildItem "$stage/Kitty Tools" -Recurse -File
    $size = [math]::Round(($files | Measure-Object Length -Sum).Sum / 1MB, 1)
    $zipSize = [math]::Round((Get-Item $zip).Length / 1MB, 1)

    # 自动更新用的校验文件（第二版 §5）：和 zip 一起当 release 附件传，格式同 sha256sum。
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    [System.IO.File]::WriteAllText(
        "$zip.sha256",
        "$hash  $([System.IO.Path]::GetFileName($zip))`n",
        [System.Text.UTF8Encoding]::new($false))

    # PLAN-setup-inno：用 Inno Setup 7 编安装程序，装的就是打 zip 的那个目录（和 zip 一模一样）。
    $setupExe = Join-Path $outRoot "$stem-windows-$($target.Label)-setup.exe"
    if (Test-Path $setupExe) {
        Remove-Item $setupExe -Force
    }

    Write-Host "编安装程序 $($target.Label)..."
    & $iscc /Q "/DAppVersion=$version" "/DArch=$($target.Label)" "/DSourceDir=$stage\Kitty Tools" "/O$outRoot" `
        "/F$stem-windows-$($target.Label)-setup" $innoScript
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path $setupExe)) {
        throw "安装程序 $($target.Label) 编译失败（ISCC exit $LASTEXITCODE）"
    }

    $setupHash = (Get-FileHash $setupExe -Algorithm SHA256).Hash.ToLowerInvariant()
    [System.IO.File]::WriteAllText(
        "$setupExe.sha256",
        "$setupHash  $([System.IO.Path]::GetFileName($setupExe))`n",
        [System.Text.UTF8Encoding]::new($false))
    $setupSize = [math]::Round((Get-Item $setupExe).Length / 1MB, 1)
    $manifestAssets[$target.Label] = [ordered]@{
        url = "$releaseBase/download/$tag/$([System.IO.Path]::GetFileName($zip))"
        sha256 = $hash
        size = (Get-Item $zip).Length
    }

    $summary += "$($target.Label)：$size MB / $($files.Count) 个文件（不含 pdb），zip $zipSize MB，sha256 $($hash.Substring(0, 12))…；" +
        "安装包 $setupSize MB，sha256 $($setupHash.Substring(0, 12))…"
}

# 更新清单（文件名和 Core/UpdateManifest.FileName / BetaFileName 一样，单测比对）：UTF-8 不带 BOM。
$manifest = [ordered]@{ version = $version; build = $BuildNumber; page = "$releaseBase/tag/$tag" }
# 这一版的摘要（PLAN-v45 R243，同 mac build-dmg.sh 的 summary / summaryEn）：App 更新前就在提示、关于页露一句。只加新键，旧版本不认、照旧能读。
# 测试版的由 build-beta.ps1 补
if (-not $Beta) {
    $manifest['summary'] = [string]$entry.summary
    $manifest['summaryEn'] = [string]$entry.summaryEn
}
foreach ($label in $manifestAssets.Keys) {
    $manifest[$label] = $manifestAssets[$label]
}
[System.IO.File]::WriteAllText(
    (Join-Path $outRoot $manifestName), ($manifest | ConvertTo-Json -Depth 4), [System.Text.UTF8Encoding]::new($false))

if (-not $Beta) {
    $notesPath = Join-Path $outRoot 'release-notes.md'
    [System.IO.File]::WriteAllText($notesPath, $notes + "`n", [System.Text.UTF8Encoding]::new($true))
}
[System.IO.File]::WriteAllText((Join-Path $outRoot 'SIZES.txt'), ($summary -join "`r`n"), [System.Text.UTF8Encoding]::new($true))

Write-Host ''
Write-Host "产物在 $outRoot"
$summary | ForEach-Object { Write-Host "  $_" }

