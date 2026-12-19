# Runs Unity tests in batch mode. Usage: tools\run_tests.ps1 [-Platform EditMode|PlayMode]
param([string]$Platform = "EditMode")
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
$proj  = Split-Path $PSScriptRoot -Parent
$log   = Join-Path $proj "logs\tests_$Platform.log"
$xml   = Join-Path $proj "logs\results_$Platform.xml"
New-Item -ItemType Directory -Force (Join-Path $proj "logs") | Out-Null
$p = Start-Process $unity -ArgumentList "-batchmode","-nographics","-projectPath",$proj,"-runTests","-testPlatform",$Platform,"-testResults",$xml,"-logFile",$log -PassThru -Wait
"exit code: $($p.ExitCode)"
if (Test-Path $xml) { ([xml](Get-Content $xml)).'test-run' | Select-Object result,total,passed,failed,skipped | Format-List }
