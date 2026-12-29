# 录屏 HDR 换算的着色器 KittyTools/Recording/HdrToSdr.hlsl → HdrToSdrShaders.cs 里的字节码（2026-12-08）。
# 要 Windows SDK 的 fxc.exe（Visual Studio 装「Windows SDK」组件就有）。改了 .hlsl 以后在仓库根跑：
#   powershell -ExecutionPolicy Bypass -File windows/tools/hdr-shader.ps1
# 生成的 .cs 提交进来；构建和运行时都不编译着色器，App 也不加载 d3dcompiler_47.dll。
# vs_4_0 / ps_4_0：D3D 10.0 级以上的显卡和 WARP 都能跑，x64 / ARM64 用同一份。
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$source = Join-Path $root 'KittyTools\Recording\HdrToSdr.hlsl'
$target = Join-Path $root 'KittyTools\Recording\HdrToSdrShaders.cs'
$fxc = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\fxc.exe" -ErrorAction SilentlyContinue |
    Sort-Object FullName | Select-Object -Last 1
if (-not $fxc) {
    throw '找不到 fxc.exe（Windows SDK）'
}

$temp = Join-Path ([IO.Path]::GetTempPath()) ('kitty-hdr-shader-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $temp | Out-Null
try {
    $sdk = $fxc.Directory.Parent.Name
    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add('// 生成的文件，别手改：windows/tools/hdr-shader.ps1 用 fxc 编 HdrToSdr.hlsl（/Gis /O3，去掉反射和调试信息）。')
    $lines.Add("// Windows SDK $sdk。")
    $lines.Add('namespace KittyTools;')
    $lines.Add('')
    $lines.Add('internal static class HdrToSdrShaders')
    $lines.Add('{')
    $stages = @(
        @{ Profile = 'vs_4_0'; Entry = 'VS'; Name = 'Vertex' },
        @{ Profile = 'ps_4_0'; Entry = 'PS'; Name = 'Pixel' }
    )
    $first = $true
    foreach ($stage in $stages) {
        $out = Join-Path $temp ($stage.Entry + '.cso')
        & $fxc.FullName /nologo /T $stage.Profile /E $stage.Entry /Gis /O3 /Qstrip_reflect /Qstrip_debug /Fo $out $source | Out-Null
        if ($LASTEXITCODE -ne 0) {
            throw "fxc 编不过：$($stage.Entry)"
        }

        $bytes = [IO.File]::ReadAllBytes($out)
        if (-not $first) {
            $lines.Add('')
        }

        $first = $false
        $lines.Add("    /// <summary>$($stage.Profile) $($stage.Entry)，$($bytes.Length) 字节。</summary>")
        $lines.Add("    public static ReadOnlySpan<byte> $($stage.Name) => new byte[]")
        $lines.Add('    {')
        for ($at = 0; $at -lt $bytes.Length; $at += 16) {
            $row = $bytes[$at..([Math]::Min($at + 15, $bytes.Length - 1))] | ForEach-Object { '0x{0:X2},' -f $_ }
            $lines.Add('        ' + ($row -join ' '))
        }

        $lines.Add('    };')
    }

    $lines.Add('}')
    [IO.File]::WriteAllText($target, ($lines -join "`r`n") + "`r`n", (New-Object System.Text.UTF8Encoding $false))
    Write-Host "wrote $target"
}
finally {
    Remove-Item -Recurse -Force $temp
}
