[CmdletBinding()]
param(
    [string]$Version = '0.4.0',
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$releaseDll = Join-Path $root 'Plugin\bin\Release\netstandard2.1\GanvestCompany.dll'
$bundle = Join-Path $root 'UnityProject\BuildOutput\StandaloneWindows64\ganvestcompany'
$audioDir = Join-Path $root 'Audio'
$manifest = Join-Path $root 'Thunderstore\manifest.json'
$readme = Join-Path $root 'Thunderstore\README.md'
$iconSource = Join-Path $root 'Thunderstore\icon-source.png'
$notices = Join-Path $root 'ThirdPartyNotices'
$requiredAudio = @('fa.wav', 'pepe.wav', 'shneine.wav', 'watafa.wav', 'ehal-pepe-rmx.wav', 'koko-shneine-pepe.wav')

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $root 'dist' }
foreach ($path in @($releaseDll, $bundle, $manifest, $readme, $iconSource)) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required release file is missing: $path" }
}
if (!(Test-Path -LiteralPath $notices -PathType Container)) { throw "Third-party notices folder is missing: $notices" }
foreach ($name in $requiredAudio) {
    $path = Join-Path $audioDir $name
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required voice file is missing: Audio\$name" }
}

$manifestData = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
if ($manifestData.version_number -ne $Version) { throw "Manifest version does not match requested package version $Version." }

Write-Host 'Validating all six WAV files...' -ForegroundColor Cyan
python (Join-Path $PSScriptRoot 'validate_audio.py') --strict
if ($LASTEXITCODE -ne 0) { throw 'Audio validation failed. No package was created.' }

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$staging = Join-Path $OutputDirectory '.GanvestCompany-staging'
$packageName = "bloodyblad3-GanvestCompany-$Version"
$zipPath = Join-Path $OutputDirectory "$packageName.zip"
if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
$pluginStage = Join-Path $staging 'BepInEx\plugins\GanvestCompany'
$audioStage = Join-Path $pluginStage 'Audio'
New-Item -ItemType Directory -Path $audioStage -Force | Out-Null
Copy-Item -LiteralPath $manifest -Destination (Join-Path $staging 'manifest.json')
Copy-Item -LiteralPath $readme -Destination (Join-Path $staging 'README.md')
Copy-Item -LiteralPath $notices -Destination (Join-Path $staging 'ThirdPartyNotices') -Recurse
Copy-Item -LiteralPath $releaseDll -Destination $pluginStage
Copy-Item -LiteralPath $bundle -Destination $pluginStage
foreach ($name in $requiredAudio) { Copy-Item -LiteralPath (Join-Path $audioDir $name) -Destination $audioStage }

# Thunderstore requires a 256x256 PNG; crop the tracked source without modifying it.
Add-Type -AssemblyName System.Drawing
$sourceImage = [System.Drawing.Image]::FromFile($iconSource)
try {
    $side = [Math]::Min($sourceImage.Width, $sourceImage.Height)
    $left = [int](($sourceImage.Width - $side) / 2)
    $top = [int](($sourceImage.Height - $side) / 2)
    $bitmap = [System.Drawing.Bitmap]::new(256, 256)
    try {
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $destinationRect = [System.Drawing.Rectangle]::new(0, 0, 256, 256)
            $graphics.DrawImage($sourceImage, $destinationRect, $left, $top, $side, $side, [System.Drawing.GraphicsUnit]::Pixel)
        } finally { $graphics.Dispose() }
        $bitmap.Save((Join-Path $staging 'icon.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    } finally { $bitmap.Dispose() }
} finally { $sourceImage.Dispose() }

Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zipPath -CompressionLevel Optimal
Remove-Item -LiteralPath $staging -Recurse -Force
Write-Host ''
Write-Host 'THUNDERSTORE PACKAGE CREATED' -ForegroundColor Green
Write-Host $zipPath
Write-Host 'Includes manifest, README, icon, third-party notices, patched DLL, AssetBundle and six validated WAV files.'
