# Compiles District Painter against Cities: Skylines + Harmony 2 (Workshop 2040656402) and installs it locally.
# Usage:  powershell -ExecutionPolicy Bypass -File .\build.ps1 [-NoInstall] [-GameDir "...\Cities_Skylines"] [-HarmonyDll "..."] [-HarmonyApiDll "..."]
param(
    [switch]$NoInstall,
    [string]$GameDir = "",
    [string]$HarmonyDll = "",
    [string]$HarmonyApiDll = ""
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

# Locate Steam libraries (registry + libraryfolders.vdf)
$steam = (Get-ItemProperty HKCU:\Software\Valve\Steam -ErrorAction SilentlyContinue).SteamPath
$libraries = @()
if ($steam) {
    $libraries += $steam
    $vdf = Join-Path $steam "steamapps\libraryfolders.vdf"
    if (Test-Path $vdf) {
        Select-String -Path $vdf -Pattern '"path"\s+"([^"]+)"' | ForEach-Object {
            $libraries += $_.Matches[0].Groups[1].Value -replace '\\\\', '\'
        }
    }
}
$libraries = $libraries | Select-Object -Unique

if (-not $GameDir) {
    foreach ($lib in $libraries) {
        $candidate = Join-Path $lib "steamapps\common\Cities_Skylines"
        if (Test-Path $candidate) { $GameDir = $candidate; break }
    }
}
if (-not $GameDir -or -not (Test-Path $GameDir)) { throw "Cities: Skylines not found. Pass -GameDir." }
$managed = Join-Path $GameDir "Cities_Data\Managed"

# Locate CitiesHarmony.Harmony.dll (Workshop 2040656402) and CitiesHarmony.API.dll
if (-not $HarmonyApiDll) {
    $localApi = Join-Path $root "lib\CitiesHarmony.API.dll"
    if (Test-Path $localApi) { $HarmonyApiDll = $localApi }
}
if (-not $HarmonyApiDll) {
    $localModsRoot = Join-Path $env:LOCALAPPDATA "Colossal Order\Cities_Skylines\Addons\Mods"
    if (Test-Path $localModsRoot) {
        $foundLocal = Get-ChildItem $localModsRoot -Recurse -Filter "CitiesHarmony.API.dll" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($foundLocal) { $HarmonyApiDll = $foundLocal.FullName }
    }
}
foreach ($lib in $libraries) {
    $wsRoot = Join-Path $lib "steamapps\workshop\content\255710"
    if (-not (Test-Path $wsRoot)) { continue }
    if (-not $HarmonyDll) {
        $cand = Join-Path $wsRoot "2040656402\CitiesHarmony.Harmony.dll"
        if (Test-Path $cand) { $HarmonyDll = $cand }
    }
    if (-not $HarmonyApiDll) {
        $foundApi = Get-ChildItem $wsRoot -Recurse -Filter "CitiesHarmony.API.dll" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($foundApi) { $HarmonyApiDll = $foundApi.FullName }
    }
}
if (-not $HarmonyDll -or -not (Test-Path $HarmonyDll)) {
    throw "CitiesHarmony.Harmony.dll not found (subscribe to Harmony 2, Workshop 2040656402, or pass -HarmonyDll)."
}
if (-not $HarmonyApiDll -or -not (Test-Path $HarmonyApiDll)) {
    throw "CitiesHarmony.API.dll not found. Place it in .\lib\, install any Harmony-based mod, or pass -HarmonyApiDll (NuGet: CitiesHarmony.API)."
}

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (-not (Test-Path $csc)) { throw "C# compiler (csc.exe) not found under .NET Framework v4.0.30319." }

$binDir = Join-Path $root "bin"
New-Item -ItemType Directory -Force $binDir | Out-Null
$out = Join-Path $binDir "DistrictPainter.dll"

$sources = Get-ChildItem (Join-Path $root "src") -Recurse -Filter *.cs | ForEach-Object { $_.FullName }
$refs = @("mscorlib", "System", "System.Core", "System.Xml", "UnityEngine", "ICities", "ColossalManaged", "Assembly-CSharp") |
    ForEach-Object { "/r:" + (Join-Path $managed "$_.dll") }
$refs += "/r:$HarmonyDll"
$refs += "/r:$HarmonyApiDll"

Write-Host "Game:    $GameDir"
Write-Host "Harmony: $HarmonyDll"
Write-Host "API:     $HarmonyApiDll"
& $csc /nologo /noconfig /nostdlib+ /codepage:65001 /target:library /optimize+ /debug- /warn:4 /nowarn:1685 "/out:$out" $refs $sources
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
Write-Host "Built:   $out"

if (-not $NoInstall) {
    $modDir = Join-Path $env:LOCALAPPDATA "Colossal Order\Cities_Skylines\Addons\Mods\DistrictPainter"
    New-Item -ItemType Directory -Force $modDir | Out-Null
    Copy-Item $out $modDir -Force
    if ((Resolve-Path $HarmonyApiDll).Path -ne (Join-Path $modDir "CitiesHarmony.API.dll")) {
        Copy-Item $HarmonyApiDll $modDir -Force
    }
    Write-Host "Installed to: $modDir"
}
