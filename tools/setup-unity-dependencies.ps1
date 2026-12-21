[CmdletBinding()]
param(
    [string]$GameDir = 'D:\games\SteamLibrary\steamapps\common\Lethal Company',
    [string]$ProfileDir = (Join-Path $env:APPDATA 'Thunderstore Mod Manager\DataFolder\LethalCompany\profiles\self')
)

$ErrorActionPreference = 'Stop'
$ProjectRoot = Split-Path -Parent $PSScriptRoot
$UnityPluginsDir = Join-Path $ProjectRoot 'UnityProject\Assets\Plugins'
$ManagedDir = Join-Path $GameDir 'Lethal Company_Data\Managed'
$ProfileBepInExDir = Join-Path $ProfileDir 'BepInEx'
$CoreDir = Join-Path $ProfileBepInExDir 'core'
$ProfilePluginsDir = Join-Path $ProfileBepInExDir 'plugins'
$MMHookDir = Join-Path $ProfilePluginsDir 'MMHOOK'
$PluginProject = Join-Path $ProjectRoot 'Plugin\GanvestCompany.csproj'
$PluginDebugDll = Join-Path $ProjectRoot 'Plugin\bin\Debug\netstandard2.1\GanvestCompany.dll'

function Copy-RequiredDll {
    param(
        [Parameter(Mandatory = $true)][string]$SourceDirectory,
        [Parameter(Mandatory = $true)][string]$FileName
    )

    $source = Join-Path $SourceDirectory $FileName
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) {
        throw "Required dependency not found: $source"
    }

    Copy-Item -LiteralPath $source -Destination $UnityPluginsDir -Force
    Write-Host "[OK] $FileName" -ForegroundColor Green
}

Write-Host '=== Ganvest Company: restore local Unity dependencies ===' -ForegroundColor Cyan

if (!(Test-Path -LiteralPath (Join-Path $GameDir 'Lethal Company.exe') -PathType Leaf)) {
    throw "Lethal Company installation not found: $GameDir"
}
if (!(Test-Path -LiteralPath $ManagedDir -PathType Container)) {
    throw "Game Managed directory not found: $ManagedDir"
}
if (!(Test-Path -LiteralPath $CoreDir -PathType Container)) {
    throw "BepInEx core directory not found: $CoreDir"
}
if (!(Test-Path -LiteralPath $MMHookDir -PathType Container)) {
    throw "MMHOOK directory not found: $MMHookDir. Install/run HookGenPatcher in this profile first."
}
if (!(Test-Path -LiteralPath $UnityPluginsDir -PathType Container)) {
    New-Item -ItemType Directory -Force -Path $UnityPluginsDir | Out-Null
}
if (!(Test-Path -LiteralPath $PluginProject -PathType Leaf)) {
    throw "Plugin project not found: $PluginProject"
}

$GameDlls = @(
    'AmazingAssets.TerrainToMesh.dll',
    'Assembly-CSharp-firstpass.dll',
    'ClientNetworkTransform.dll',
    'DissonanceVoip.dll',
    'DunGen.dll',
    'DunGen.Integration.ASPP.dll',
    'DunGen.Integration.UnityNav.dll',
    'Facepunch Transport for Netcode for GameObjects.dll',
    'Facepunch.Steamworks.Win64.dll',
    'Newtonsoft.Json.dll',
    'UnityEngine.UI.dll',
    'Unity.ProBuilder.Csg.dll',
    'Unity.ProBuilder.dll',
    'Unity.ProBuilder.KdTree.dll',
    'Unity.ProBuilder.Poly2Tri.dll',
    'Unity.ProBuilder.Stl.dll'
)

$CoreDlls = @(
    '0Harmony.dll',
    '0Harmony20.dll',
    'BepInEx.dll',
    'BepInEx.Preloader.dll',
    'HarmonyXInterop.dll',
    'Mono.Cecil.dll',
    'Mono.Cecil.Mdb.dll',
    'Mono.Cecil.Pdb.dll',
    'Mono.Cecil.Rocks.dll',
    'MonoMod.RuntimeDetour.dll',
    'MonoMod.Utils.dll'
)

$MMHookDlls = @(
    'MMHOOK_Assembly-CSharp.dll',
    'MMHOOK_DissonanceVoip.dll'
)

Write-Host "`n=== Copy game-managed DLLs ===" -ForegroundColor Cyan
foreach ($name in $GameDlls) {
    Copy-RequiredDll -SourceDirectory $ManagedDir -FileName $name
}

Write-Host "`n=== Copy BepInEx core DLLs ===" -ForegroundColor Cyan
foreach ($name in $CoreDlls) {
    Copy-RequiredDll -SourceDirectory $CoreDir -FileName $name
}

Write-Host "`n=== Copy generated MMHOOK DLLs ===" -ForegroundColor Cyan
foreach ($name in $MMHookDlls) {
    Copy-RequiredDll -SourceDirectory $MMHookDir -FileName $name
}

Write-Host "`n=== Verify repository-provided dependencies ===" -ForegroundColor Cyan
$LethalLibDll = Join-Path $UnityPluginsDir 'LethalLib.dll'
$TemplateDll = Join-Path $UnityPluginsDir 'Hamunii.ExampleEnemy.dll'
if (!(Test-Path -LiteralPath $LethalLibDll -PathType Leaf)) {
    throw "Repository-provided LethalLib.dll is missing: $LethalLibDll"
}
Write-Host '[OK] LethalLib.dll (provided by repository)' -ForegroundColor Green
if (!(Test-Path -LiteralPath $TemplateDll -PathType Leaf)) {
    throw "Repository-provided Hamunii.ExampleEnemy.dll is missing: $TemplateDll"
}
Write-Host '[OK] Hamunii.ExampleEnemy.dll (provided by repository)' -ForegroundColor Green

Write-Host "`n=== Build GanvestCompany editor assembly (Debug) ===" -ForegroundColor Cyan
$env:LETHAL_COMPANY_DIR = $GameDir
$buildArgs = @(
    'build', $PluginProject,
    '--configuration', 'Debug',
    "-p:BepInExDir=$CoreDir"
)
& dotnet @buildArgs
if ($LASTEXITCODE -ne 0) {
    throw "GanvestCompany Debug build failed with exit code $LASTEXITCODE"
}
if (!(Test-Path -LiteralPath $PluginDebugDll -PathType Leaf)) {
    throw "Debug assembly was not produced: $PluginDebugDll"
}
Copy-Item -LiteralPath $PluginDebugDll -Destination $UnityPluginsDir -Force
Write-Host '[OK] GanvestCompany.dll copied from Plugin/bin/Debug' -ForegroundColor Green

Write-Host "`n=== Complete ===" -ForegroundColor Green
Write-Host "Unity Plugins directory: $UnityPluginsDir"
Write-Host 'Local DLLs have been restored. Unity may need to refresh/reimport Assets.'
Write-Host 'These generated DLL copies are intentionally excluded by UnityProject/.gitignore.'
