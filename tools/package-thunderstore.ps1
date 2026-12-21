[CmdletBinding()]
param(
    [string]$Version = '1.0.0',
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$releaseDll = Join-Path $root 'Plugin\bin\Release\netstandard2.1\GanvestCompany.dll'
$bundle = Join-Path $root 'UnityProject\BuildOutput\StandaloneWindows64\ganvestcompany'
$audioDir = Join-Path $root 'Audio'
$manifest = Join-Path $root 'Thunderstore\manifest.json'
$readme = Join-Path $root 'Thunderstore\README.md'
$iconFile = Join-Path $root 'Thunderstore\icon.png'
$notices = Join-Path $root 'ThirdPartyNotices'
$requiredAudio = @('fa.wav', 'pepe.wav', 'shneine.wav', 'watafa.wav', 'ehal-pepe-rmx.wav', 'koko-shneine-pepe.wav')

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $root 'dist' }
foreach ($requiredPath in @($releaseDll, $bundle, $manifest, $readme, $iconFile)) {
    if (!(Test-Path -LiteralPath $requiredPath -PathType Leaf)) { throw "Required release file is missing: $requiredPath" }
}
if (!(Test-Path -LiteralPath $notices -PathType Container)) { throw "Third-party notices folder is missing: $notices" }
foreach ($name in $requiredAudio) {
    $audioPath = Join-Path $audioDir $name
    if (!(Test-Path -LiteralPath $audioPath -PathType Leaf)) { throw "Required voice file is missing: Audio\$name" }
}

$manifestData = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
if ([string]$manifestData.name -notmatch '^[A-Za-z0-9_]{1,128}$') {
    throw 'Thunderstore manifest name must contain only letters, digits and underscores (max 128 characters).'
}
$description = [string]$manifestData.description
if ([string]::IsNullOrWhiteSpace($description) -or $description.Length -gt 250) {
    throw 'Thunderstore manifest description must contain 1-250 characters.'
}
if ([string]::IsNullOrWhiteSpace([string]$manifestData.website_url)) {
    throw 'Thunderstore manifest website_url must not be empty.'
}
if ($Version -notmatch '^\d+\.\d+\.\d+if ($manifestData.dependencies -notcontains 'BepInEx-BepInExPack-5.4.2100' -or $manifestData.dependencies -notcontains 'Evaisa-LethalLib-1.2.0') {
    throw 'Thunderstore manifest is missing a required dependency.'
}
if ($manifestData.dependencies -contains 'AinaVT-LethalConfig-1.4.6') {
    throw 'LethalConfig is optional and must not be a required manifest dependency.'
}

# Validate the package icon before creating the staging directory.
Add-Type -AssemblyName System.Drawing
$iconImage = [System.Drawing.Image]::FromFile($iconFile)
try {
    if ($iconImage.Width -ne 256 -or $iconImage.Height -ne 256) {
        throw "Thunderstore icon must be exactly 256x256 pixels; found $($iconImage.Width)x$($iconImage.Height)."
    }
    if ($iconImage.RawFormat.Guid -ne [System.Drawing.Imaging.ImageFormat]::Png.Guid) {
        throw 'Thunderstore icon must be a PNG file.'
    }
} finally {
    $iconImage.Dispose()
}

Write-Host 'Validating all six WAV files...' -ForegroundColor Cyan
python (Join-Path $PSScriptRoot 'validate_audio.py') --strict
if ($LASTEXITCODE -ne 0) { throw 'Audio validation failed. No package was created.' }

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$staging = Join-Path $OutputDirectory '.LethalGanvest-staging'
$packageName = "bloodyblad3-LethalGanvest-$Version"
$zipPath = Join-Path $OutputDirectory "$packageName.zip"
if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }

$pluginStage = Join-Path $staging 'BepInEx\plugins\GanvestCompany'
$audioStage = Join-Path $pluginStage 'Audio'
New-Item -ItemType Directory -Path $audioStage -Force | Out-Null

Copy-Item -LiteralPath $manifest -Destination (Join-Path $staging 'manifest.json')
Copy-Item -LiteralPath $readme -Destination (Join-Path $staging 'README.md')
Copy-Item -LiteralPath $iconFile -Destination (Join-Path $staging 'icon.png')
Copy-Item -LiteralPath $notices -Destination (Join-Path $staging 'ThirdPartyNotices') -Recurse
Copy-Item -LiteralPath $releaseDll -Destination $pluginStage
Copy-Item -LiteralPath $bundle -Destination $pluginStage
foreach ($name in $requiredAudio) {
    Copy-Item -LiteralPath (Join-Path $audioDir $name) -Destination $audioStage
}

# Thunderstore requires these three files at the ZIP root.
foreach ($requiredRootFile in @('manifest.json', 'README.md', 'icon.png')) {
    if (!(Test-Path -LiteralPath (Join-Path $staging $requiredRootFile) -PathType Leaf)) {
        throw "Thunderstore package root is missing required file: $requiredRootFile"
    }
}

Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zipPath -CompressionLevel Optimal
Remove-Item -LiteralPath $staging -Recurse -Force
Write-Host ''
Write-Host 'THUNDERSTORE PACKAGE CREATED' -ForegroundColor Green
Write-Host $zipPath
Write-Host 'Includes manifest, README, 256x256 icon, third-party notices, patched DLL, AssetBundle and six validated WAV files.'
) {
    throw "Package version must be semantic Major.Minor.Patch (for example 1.0.0)."
}
if ($manifestData.version_number -ne $Version) {
    throw "Manifest version does not match requested package version $Version."
}

$pluginSource = Get-Content -LiteralPath (Join-Path $root 'Plugin\src\GanvestPlugin.cs') -Raw
if ($pluginSource -notmatch 'PluginVersion\s*=\s*"([^"]+)"') {
    throw 'Could not read PluginVersion from GanvestPlugin.cs.'
}
$pluginVersion = $Matches[1]
if ($pluginVersion -ne $Version) {
    throw "PluginVersion $pluginVersion does not match requested package version $Version."
}

[xml]$projectXml = Get-Content -LiteralPath (Join-Path $root 'Plugin\GanvestCompany.csproj') -Raw
$projectVersion = [string]$projectXml.Project.PropertyGroup.Version
if ($projectVersion -ne $Version) {
    throw "Project version $projectVersion does not match requested package version $Version."
}
if ($manifestData.dependencies -notcontains 'BepInEx-BepInExPack-5.4.2100' -or $manifestData.dependencies -notcontains 'Evaisa-LethalLib-1.2.0') {
    throw 'Thunderstore manifest is missing a required dependency.'
}
if ($manifestData.dependencies -contains 'AinaVT-LethalConfig-1.4.6') {
    throw 'LethalConfig is optional and must not be a required manifest dependency.'
}

# Validate the package icon before creating the staging directory.
Add-Type -AssemblyName System.Drawing
$iconImage = [System.Drawing.Image]::FromFile($iconFile)
try {
    if ($iconImage.Width -ne 256 -or $iconImage.Height -ne 256) {
        throw "Thunderstore icon must be exactly 256x256 pixels; found $($iconImage.Width)x$($iconImage.Height)."
    }
    if ($iconImage.RawFormat.Guid -ne [System.Drawing.Imaging.ImageFormat]::Png.Guid) {
        throw 'Thunderstore icon must be a PNG file.'
    }
} finally {
    $iconImage.Dispose()
}

Write-Host 'Validating all six WAV files...' -ForegroundColor Cyan
python (Join-Path $PSScriptRoot 'validate_audio.py') --strict
if ($LASTEXITCODE -ne 0) { throw 'Audio validation failed. No package was created.' }

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$staging = Join-Path $OutputDirectory '.LethalGanvest-staging'
$packageName = "bloodyblad3-LethalGanvest-$Version"
$zipPath = Join-Path $OutputDirectory "$packageName.zip"
if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }

$pluginStage = Join-Path $staging 'BepInEx\plugins\GanvestCompany'
$audioStage = Join-Path $pluginStage 'Audio'
New-Item -ItemType Directory -Path $audioStage -Force | Out-Null

Copy-Item -LiteralPath $manifest -Destination (Join-Path $staging 'manifest.json')
Copy-Item -LiteralPath $readme -Destination (Join-Path $staging 'README.md')
Copy-Item -LiteralPath $iconFile -Destination (Join-Path $staging 'icon.png')
Copy-Item -LiteralPath $notices -Destination (Join-Path $staging 'ThirdPartyNotices') -Recurse
Copy-Item -LiteralPath $releaseDll -Destination $pluginStage
Copy-Item -LiteralPath $bundle -Destination $pluginStage
foreach ($name in $requiredAudio) {
    Copy-Item -LiteralPath (Join-Path $audioDir $name) -Destination $audioStage
}

# Thunderstore requires these three files at the ZIP root.
foreach ($requiredRootFile in @('manifest.json', 'README.md', 'icon.png')) {
    if (!(Test-Path -LiteralPath (Join-Path $staging $requiredRootFile) -PathType Leaf)) {
        throw "Thunderstore package root is missing required file: $requiredRootFile"
    }
}

Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zipPath -CompressionLevel Optimal
Remove-Item -LiteralPath $staging -Recurse -Force
Write-Host ''
Write-Host 'THUNDERSTORE PACKAGE CREATED' -ForegroundColor Green
Write-Host $zipPath
Write-Host 'Includes manifest, README, 256x256 icon, third-party notices, patched DLL, AssetBundle and six validated WAV files.'
