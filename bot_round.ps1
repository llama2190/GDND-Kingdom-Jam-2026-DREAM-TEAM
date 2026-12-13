# Bot turu: bot-lab kopyasÄ±nda bÃ¼tÃ¼n oynanabilir sahneleri baÅŸsÄ±z (headless) Unity ile oynatÄ±r.
# KullanÄ±m: powershell -File bot_round.ps1 [-Mode Learn|Stress] [-Minutes 2] [-Runs 100]
param([string]$Mode = "Learn", [string]$Minutes = "2", [string]$Runs = "100",
      [string]$Scenes = "Game;Level2;Level3;Level4;Level5;Tutorial;VolcanoWalk;BossFight;TestSandbox;Game25D")
$dst = $PSScriptRoot
$env:BOND_PT_MODE = $Mode; $env:BOND_PT_MINUTES = $Minutes; $env:BOND_PT_RUNS = $Runs
$env:BOND_PT_SCENES = (($Scenes -split ";") | ForEach-Object { "Assets/Scenes/$_.unity" }) -join ";"
$log = "$dst\bot_round.log"
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe"
$p = Start-Process $unity -ArgumentList "-batchmode","-projectPath","`"$dst`"","-executeMethod","PlaytestMenu.Batch","-logFile","`"$log`"" -PassThru
"pid $($p.Id)"
if (-not $p.WaitForExit(3300000)) { "TIMEOUT"; Stop-Process -Id $p.Id -Force }
"exit: $($p.ExitCode)"
Select-String -Path $log -Pattern "^\[Playtest\]|error CS" | ForEach-Object { $_.Line } | Select-Object -First 30
"exceptions: " + (Select-String -Path $log -Pattern "Exception:").Count
$r = Get-ChildItem "$dst\PlaytestReports\*.md" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
"report: " + $r.FullName
