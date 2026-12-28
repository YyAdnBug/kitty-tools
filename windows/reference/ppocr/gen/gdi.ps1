# Renders the GDI+ cases (ClearType text, photo-like notices) listed in gdi_cases.json into images/.
param([string]$Root)
Add-Type -Path (Join-Path $Root 'gen\gdi.cs') -ReferencedAssemblies System.Drawing
$cases = Get-Content -Raw -Encoding UTF8 (Join-Path $Root 'gen\gdi_cases.json') | ConvertFrom-Json
foreach ($p in $cases.PSObject.Properties) {
    $c = $p.Value
    $out = Join-Path $Root ("images\" + $p.Name + ".png")
    if ($c.kind -eq 'cleartype') {
        [Gdi]::ClearType($out, [string[]]$c.gt, [string[]]$c.backs)
    } else {
        [Gdi]::Photo($out, [string[]]$c.gt, [float]$c.font, [float]$c.angle, [float]$c.blur, [int]$c.seed, [int]$c.width, [int]$c.height)
    }
    "{0} {1}" -f $p.Name, (Get-Item $out).Length
}
