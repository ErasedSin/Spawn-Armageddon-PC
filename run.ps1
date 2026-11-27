param([int]$Seconds = 20, [int]$Shots = 0)
$env:GC_SHOT_EVERY = "$Shots"
$env:GC_SHOT_DIR = "C:/dev/spawn-native/spawn/shots"
Set-Location C:\dev\spawn-native\spawn
$err = cmake --build build --config Release --target ik_launcher -- /m /v:q 2>&1 | Select-String " error "
if ($err) { $err | Select-Object -First 10; exit 1 }
$p = Start-Process -FilePath .\build\Release\ik_launcher.exe -ArgumentList "spawn.iso" -RedirectStandardOutput run_out.txt -RedirectStandardError run_err.txt -PassThru -NoNewWindow
$null = $p.WaitForExit($Seconds * 1000)
if (!$p.HasExited) { "running after $Seconds s"; Stop-Process $p -Force } else { "exit code $($p.ExitCode)" }
Start-Sleep -Milliseconds 300
$lines = Get-Content run_out.txt
$tot = $lines | Select-String "total (\d+)\)" | Select-Object -Last 1
if ($tot) { "functions: " + $tot.Matches[0].Groups[1].Value }
$lines | Where-Object { $_ -notmatch "^\[(HB|Poll|Watchdog)\]" -and $_ -notmatch "^\s+\d+: func_" -and $_ -notmatch "^\[Trace\] last" -and $_ -notmatch "^\[Trace\] (summary|top)" } | Select-Object -Skip 50 | Select-Object -Last 25
"---- stuck at"
$lines | Select-String "last function entered|cpu state|^\[Poll\]" | Select-Object -Last 3
$t = $lines | Select-String "^\s+\d+: func_" | Select-Object -Last 8
$t
Get-Content run_err.txt -Tail 10
