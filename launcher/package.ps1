# Builds the folder people play from: Spawn.exe (launcher) plus game\ with
# the recompiled exe, the Visual C++ runtime DLLs and the licenses. The game
# disc is never included. -Zip also writes a zip next to the folder; -NoArt
# leaves the official cover art out of the launcher (use it for releases).
param(
    [string]$GameExe = "C:\dev\spawn-native\spawn\build-pgo\ik_launcher.exe",
    [string]$Out = "C:\dev\spawn-native\dist\Spawn Armageddon PC",
    [switch]$Zip,
    [switch]$NoArt
)
$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$spawn = "C:\dev\spawn-native\spawn"

& (Join-Path $root "build.ps1") -Out (Join-Path $Out "Spawn.exe") -NoArt:$NoArt | Out-Null
$game = Join-Path $Out "game"
New-Item -ItemType Directory -Force $game | Out-Null
Copy-Item $GameExe (Join-Path $game "Spawn Armageddon.exe") -Force

$crt = Get-ChildItem "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Redist\MSVC\*\x64\Microsoft.VC143.CRT" -Directory | Select-Object -Last 1
foreach ($dll in "msvcp140.dll", "vcruntime140.dll", "vcruntime140_1.dll") {
    Copy-Item (Join-Path $crt.FullName $dll) (Join-Path $game $dll) -Force
}

$cache = Join-Path $spawn "shader_cache"
if (Test-Path $cache) {
    New-Item -ItemType Directory -Force (Join-Path $game "shader_cache") | Out-Null
    Copy-Item (Join-Path $cache "*") (Join-Path $game "shader_cache") -Force
}

Copy-Item "C:\dev\spawn-native\LICENSE" (Join-Path $game "LICENSE.txt") -Force
Copy-Item "C:\dev\spawn-native\gcrecomp\LICENSE" (Join-Path $game "LICENSE-gcrecomp.txt") -Force
Copy-Item (Join-Path $spawn "LICENSE") (Join-Path $game "LICENSE-spawn-recomp.txt") -Force
Copy-Item (Join-Path $root "LEIA-ME.txt") (Join-Path $Out "LEIA-ME.txt") -Force

if ($Zip) {
    $z = "$Out.zip"
    if (Test-Path $z) { Remove-Item $z }
    Compress-Archive -Path (Join-Path $Out "*") -DestinationPath $z
    "zip: $z"
}
"ok: $Out"
