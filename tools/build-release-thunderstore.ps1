[CmdletBinding()]
param(
    [string]$GameDir = 'D:\games\SteamLibrary\steamapps\common\Lethal Company',
    [string]$BepInExCore = (Join-Path $env:APPDATA 'Thunderstore Mod Manager\DataFolder\LethalCompany\profiles\self\BepInEx\core'),
    [string]$PluginsDir = ''
)

$ErrorActionPreference = 'Stop'

function Assert-Path {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Description
    )
    if (-not (Test-Path -LiteralPath $Path)) {
        throw "$Description not found: $Path"
    }
}

$projectRoot = Split-Path -Parent $PSScriptRoot
$pluginDir = Join-Path $projectRoot 'Plugin'
$csproj = Join-Path $pluginDir 'GanvestCompany.csproj'
$toolManifest = Join-Path $pluginDir '.config\dotnet-tools.json'
$managedDir = Join-Path $GameDir 'Lethal Company_Data\Managed'
$assetBundle = Join-Path $projectRoot 'UnityProject\BuildOutput\StandaloneWindows64\ganvestcompany'
$releaseDll = Join-Path $pluginDir 'bin\Release\netstandard2.1\GanvestCompany.dll'

if ([string]::IsNullOrWhiteSpace($PluginsDir)) {
    $bepInExRoot = Split-Path -Parent $BepInExCore
    $PluginsDir = Join-Path $bepInExRoot 'plugins\GanvestCompany'
}

Assert-Path (Join-Path $managedDir 'Assembly-CSharp.dll') 'Lethal Company Assembly-CSharp.dll'
Assert-Path (Join-Path $managedDir 'Unity.Netcode.Runtime.dll') 'Unity.Netcode.Runtime.dll'
Assert-Path (Join-Path $BepInExCore 'BepInEx.dll') 'BepInEx core'
Assert-Path $csproj 'GanvestCompany project file'
Assert-Path $toolManifest 'Local .NET tool manifest'
Assert-Path $assetBundle 'Windows AssetBundle (build it in Unity first)'

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET SDK was not found in PATH. Install/repair the .NET SDK first.'
}

Write-Host ''
Write-Host 'Ganvest Company 1.0.0 - Release build and Thunderstore deployment' -ForegroundColor Cyan
Write-Host "Project:      $projectRoot"
Write-Host "Game:         $GameDir"
Write-Host "BepInEx core: $BepInExCore"
Write-Host "Deploy to:    $PluginsDir"
Write-Host ''

$audioDir = Join-Path $projectRoot 'Audio'
$requiredAudio = @('fa.wav', 'pepe.wav', 'shneine.wav', 'watafa.wav', 'ehal-pepe-rmx.wav', 'koko-shneine-pepe.wav')
foreach ($name in $requiredAudio) {
    if (!(Test-Path -LiteralPath (Join-Path $audioDir $name) -PathType Leaf)) {
        throw "Required Ganvest voice file is missing: Audio\\$name. Add all six WAV recordings before making a release."
    }
}
Write-Host 'Validating the six required WAV files...' -ForegroundColor Cyan
python (Join-Path $PSScriptRoot 'validate_audio.py') --strict
if ($LASTEXITCODE -ne 0) { throw 'Audio validation failed. Release build stopped.' }

$audioFiles = @(Get-ChildItem -LiteralPath $audioDir -Filter '*.wav' -File -ErrorAction SilentlyContinue)
if ($audioFiles.Count -eq 0) {
    Write-Warning 'No WAV files found in Audio. The mod will load without voice clips until recordings are added.'
}
else {
    Write-Host ("WAV files found: " + (($audioFiles | Select-Object -ExpandProperty Name) -join ', '))
}

Write-Host 'Restoring local NetcodePatcher tool...' -ForegroundColor Yellow
Push-Location $pluginDir
try {
    & dotnet tool restore --tool-manifest $toolManifest
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet tool restore failed with exit code $LASTEXITCODE."
    }

    Write-Host ''
    Write-Host 'Building Release, running NetcodePatcher, and deploying...' -ForegroundColor Yellow
    $buildArgs = @(
        'build', $csproj,
        '-c', 'Release',
        "/p:GameDir=$GameDir",
        "/p:BepInExDir=$BepInExCore",
        "/p:PluginsDir=$PluginsDir"
    )
    & dotnet @buildArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Release build failed with exit code $LASTEXITCODE. Review compiler/NetcodePatcher output above."
    }
}
finally {
    Pop-Location
}

$deployedDll = Join-Path $PluginsDir 'GanvestCompany.dll'
$deployedBundle = Join-Path $PluginsDir 'ganvestcompany'
Assert-Path $releaseDll 'Compiled Release DLL'
Assert-Path $deployedDll 'Deployed plugin DLL'
Assert-Path $deployedBundle 'Deployed AssetBundle'

$sourceDllHash = (Get-FileHash -LiteralPath $releaseDll -Algorithm SHA256).Hash
$deployedDllHash = (Get-FileHash -LiteralPath $deployedDll -Algorithm SHA256).Hash
if ($sourceDllHash -ne $deployedDllHash) {
    throw 'Deployed DLL hash does not match the Release DLL. Do not launch the game.'
}

$sourceBundleHash = (Get-FileHash -LiteralPath $assetBundle -Algorithm SHA256).Hash
$deployedBundleHash = (Get-FileHash -LiteralPath $deployedBundle -Algorithm SHA256).Hash
if ($sourceBundleHash -ne $deployedBundleHash) {
    throw 'Deployed AssetBundle hash does not match the Unity build. Do not launch the game.'
}

Write-Host ''
Write-Host 'RELEASE BUILD AND DEPLOYMENT SUCCEEDED' -ForegroundColor Green
Write-Host "Release DLL:  $releaseDll"
Write-Host "Installed to: $PluginsDir"
Write-Host 'Verified: DLL and AssetBundle SHA-256 hashes match their build outputs.' -ForegroundColor Green
Write-Host ''
