param(
    [Parameter(Mandatory = $false)]
    [string]$GameDir = $env:LETHAL_COMPANY_DIR,
    [switch]$NoDeploy
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$pluginDir = Join-Path $root 'Plugin'
$project = Join-Path $pluginDir 'GanvestCompany.csproj'

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    $candidates = @(
        "${env:ProgramFiles(x86)}\Steam\steamapps\common\Lethal Company",
        "$env:ProgramFiles\Steam\steamapps\common\Lethal Company",
        "$env:LOCALAPPDATA\Programs\Steam\steamapps\common\Lethal Company"
    )
    $GameDir = $candidates | Where-Object { Test-Path (Join-Path $_ 'Lethal Company_Data\Managed\Assembly-CSharp.dll') } | Select-Object -First 1
}

if ([string]::IsNullOrWhiteSpace($GameDir) -or !(Test-Path (Join-Path $GameDir 'Lethal Company_Data\Managed\Assembly-CSharp.dll'))) {
    throw 'Could not locate Lethal Company. Pass -GameDir "C:\path\to\Lethal Company" or set LETHAL_COMPANY_DIR.'
}
if (!(Test-Path (Join-Path $GameDir 'BepInEx\core\BepInEx.dll'))) {
    throw 'BepInEx is missing from the selected game directory. Install BepInExPack first.'
}
if (!(Test-Path (Join-Path $pluginDir '.config\dotnet-tools.json'))) {
    throw 'Local .NET tool manifest is missing.'
}
if (!(Test-Path (Join-Path $root 'UnityProject\BuildOutput\StandaloneWindows64\ganvestcompany'))) {
    throw 'AssetBundle is missing. Build it from Unity 2022.3.9f1 first.'
}

Write-Host 'Restoring local .NET tools...'
dotnet tool restore --tool-manifest (Join-Path $pluginDir '.config\dotnet-tools.json')
if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed.' }

Write-Host 'Building and NetcodePatcher-processing Ganvest Company...'
$deployArgs = @('/p:GameDir=' + $GameDir)
if ($NoDeploy) { $deployArgs += '/p:SkipDeploy=true' }
dotnet build $project -c Release @deployArgs
if ($LASTEXITCODE -ne 0) { throw 'Release build failed. Check the compiler / NetcodePatcher output above.' }

Write-Host 'Success: patched GanvestCompany.dll built.'
if (!$NoDeploy) {
    Write-Host ('Installed to: ' + (Join-Path $GameDir 'BepInEx\plugins\GanvestCompany'))
}
