# 拉识字模型（PP-OCRv6 small，PLAN-v59 §3.1）到 KittyTools/Resources/Ocr/：模型不进仓库（一个版本 31 MB，每换一次都永久留在历史里），
# 按固定版本号从 PaddlePaddle 官方仓库下、核 SHA-256。已经有、哈希对得上的跳过。
#   powershell -NoProfile -ExecutionPolicy Bypass -File windows/tools/fetch-ocr-models.ps1
# build-release.ps1 打包前会自己跑一遍；开发时没拉也能编、能跑（识字走系统的），Release 发布缺模型会失败（KittyTools.csproj）。
# 换模型：地址里的版本号、SHA-256、字表（ppocrv6_small_dict.txt，从模型自带的 inference.yml 抽）、Resources/open-source-licenses.txt 里那一段一起换，再跑一遍 --ocr-probe。
[CmdletBinding()]
param(
    # 放到哪（默认就是工程里那个目录）
    [string]$Destination
)

$ErrorActionPreference = 'Stop'
# 不写成参数的默认值：PS 5.1 用 -File 跑时，那里的 $PSScriptRoot 还是空的
if (-not $Destination) {
    $Destination = Join-Path (Split-Path -Parent $PSScriptRoot) 'KittyTools/Resources/Ocr'
}

# PS 5.1 默认只开 TLS 1.0；进度条会把下载拖慢十倍
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$ProgressPreference = 'SilentlyContinue'

$models = @(
    @{
        Name = 'ppocrv6_small_det.onnx'
        Url = 'https://huggingface.co/PaddlePaddle/PP-OCRv6_small_det_onnx/resolve/28fe5895c24fd108c19eb3e8479f4ab385fbfc62/inference.onnx'
        Sha256 = 'd73e0058b7a8086bbd57f3d10b8bcd4ff95363f67e06e2762b5e814fe9c9410e'
    },
    @{
        Name = 'ppocrv6_small_rec.onnx'
        Url = 'https://huggingface.co/PaddlePaddle/PP-OCRv6_small_rec_onnx/resolve/b8f84f0b80c529de40b4fbb3544b84fa7233a513/inference.onnx'
        Sha256 = '5435fd747c9e0efe15a96d0b378d5bd157e9492ed8fd80edf08f30d02fa24634'
    }
)

New-Item -ItemType Directory -Force $Destination | Out-Null
foreach ($model in $models) {
    $path = Join-Path $Destination $model.Name
    if ((Test-Path $path) -and (Get-FileHash $path -Algorithm SHA256).Hash -eq $model.Sha256) {
        Write-Host "$($model.Name)：已经有，哈希对得上"
        continue
    }

    # 先写临时名，核对了再改名：中途断了、哈希不对都不会留下一个看着像样的坏模型
    $partial = "$path.partial"
    Write-Host "$($model.Name)：下载中…"
    try {
        Invoke-WebRequest -Uri $model.Url -OutFile $partial -UseBasicParsing
        $hash = (Get-FileHash $partial -Algorithm SHA256).Hash
        if ($hash -ne $model.Sha256) {
            throw "$($model.Name) 的 SHA-256 对不上：下到的是 $($hash.ToLowerInvariant())，应该是 $($model.Sha256)"
        }

        Move-Item $partial $path -Force
    }
    finally {
        Remove-Item $partial -Force -ErrorAction SilentlyContinue
    }

    Write-Host "$($model.Name)：好了（$([math]::Round((Get-Item $path).Length / 1MB, 1)) MB）"
}
