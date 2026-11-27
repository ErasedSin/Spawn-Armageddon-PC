param([string]$Exe = ".\build-clang\ik_launcher.exe", [int]$Seconds = 150, [int]$Shots = 0, [int]$StopSecs = 34)
$env:GC_SHOT_EVERY = "$Shots"
$env:GC_SHOT_DIR = "C:/dev/spawn-native/spawn/shots"
$env:GC_AUTO_PRESS = "1100"; $env:GC_AUTO_PRESS_STOP = "$StopSecs"; $env:GC_AUTO_PRESS_AFTER = "0100"
Set-Location C:\dev\spawn-native\spawn
$p = Start-Process -FilePath $Exe -ArgumentList "spawn.iso" -RedirectStandardOutput run_out.txt -RedirectStandardError run_err.txt -PassThru -NoNewWindow
$null = $p.WaitForExit($Seconds * 1000)
if (!$p.HasExited) { "running after $Seconds s"; Stop-Process $p -Force } else { "exit code $($p.ExitCode)" }
Start-Sleep -Milliseconds 300
Select-String -Path run_out.txt -Pattern "\[FIFO\] frame|vblanks per frame|\[FrameWait\]|\[Sleep\]" | Select-Object -Last 8 | ForEach-Object { $_.Line }
Get-Content run_err.txt -Tail 5
