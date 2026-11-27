# -NoArt leaves out the official cover art (for anything published).
param([string]$Out = "$PSScriptRoot\bin\Spawn.exe", [switch]$NoArt)
$ErrorActionPreference = "Stop"
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$icon = Join-Path $PSScriptRoot "spawn.ico"
if (!(Test-Path $icon)) { & (Join-Path $PSScriptRoot "make_icon.ps1") -Out $icon }
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null
$res = @()
$art = Join-Path $PSScriptRoot "art\header.jpg"
if (!$NoArt -and (Test-Path $art)) { $res += "/resource:$art,header.jpg" }
& $csc /nologo /target:winexe /optimize+ /codepage:65001 "/win32icon:$icon" "/out:$Out" /r:System.Windows.Forms.dll /r:System.Drawing.dll @res "$PSScriptRoot\*.cs"
if ($LASTEXITCODE -ne 0) { throw "csc falhou" }
"ok: $Out"
