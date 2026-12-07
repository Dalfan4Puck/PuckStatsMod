# Deploy the built Stats mod DLL to the local Puck client Plugins folder.
# Run this after building the solution in Release.

$ErrorActionPreference = "Stop"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectRoot = Split-Path -Parent $scriptDir

$PuckPath = "C:\Program Files (x86)\Steam\steamapps\common\Puck"
$sourceDll = Join-Path $projectRoot "Stats\bin\Release\StatsTooltip.dll"
$destDir = Join-Path $PuckPath "Plugins\StatsTooltip"
$modJson = Join-Path $projectRoot "Stats\mod.json"

if (-not (Test-Path $sourceDll)) {
    Write-Host "ERROR: Built DLL not found at $sourceDll"
    Write-Host "Run: dotnet build Stats\Stats.csproj -c Release"
    exit 1
}

function Copy-Mod([string]$folder) {
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    $destDll = Join-Path $folder "StatsTooltip.dll"
    if (Test-Path $destDll) {
        $old = Join-Path $folder "StatsTooltip.dll.old"
        if (Test-Path $old) { Remove-Item $old -Force -ErrorAction SilentlyContinue }
        try {
            Rename-Item $destDll $old -Force -ErrorAction Stop
        } catch {
            # The game does not have the DLL locked.
        }
    }
    Copy-Item -Path $sourceDll -Destination $destDll -Force
    Copy-Item -Path $modJson -Destination (Join-Path $folder "mod.json") -Force
    Write-Host "Deployed: $destDll"
}

# Root is the fallback when a build has no matching folder.
# The client loads Plugins\StatsTooltip\B{Application.version}. 1572 loads B1572.
# B1551 stays so a 1551.1 dedicated server can still load this DLL.
Copy-Mod $destDir
Copy-Mod (Join-Path $destDir "B1551")
Copy-Mod (Join-Path $destDir "B1572")
Write-Host "Restart Puck for changes to take effect."
