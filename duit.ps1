param([ValidateSet("start", "stop", "restart")][string]$Action = "start")
$root = $PSScriptRoot
$dist = Join-Path $root "dist"
$pidFile = Join-Path $root ".duit_pids.json"

function Stop-Duit {
    if (Test-Path $pidFile) {
        try {
            $pids = Get-Content $pidFile -Raw | ConvertFrom-Json
            foreach ($id in $pids) {
                Stop-Process -Id $id -Force -ErrorAction SilentlyContinue
            }
        } catch {}
        Remove-Item $pidFile -Force -ErrorAction SilentlyContinue
    }
    Get-Process Duit.Studio, Duit.Cli, DwinTftBridge -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Get-CimInstance Win32_Process -ErrorAction SilentlyContinue | Where-Object {
        $_.CommandLine -match 'Duit\.Studio|Duit\.Cli|DwinTft|modbus-sim' -and $_.ProcessId -ne $PID
    } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Write-Host "[OK] Все окна и процессы DUIt остановлены." -ForegroundColor Green
}

function Start-Duit {
    Stop-Duit | Out-Null
    $startedPids = @()
    $simProc = Start-Process -FilePath "conhost.exe" -ArgumentList "`"$dist\Duit.Cli.exe`" modbus-sim `"$dist\registers.yaml`" 1502" -WorkingDirectory $dist -PassThru
    if ($simProc) { $startedPids += $simProc.Id }
    Start-Sleep -Milliseconds 600
    $uiProc = Start-Process -FilePath "$dist\Duit.Studio.exe" -WorkingDirectory $dist -PassThru
    if ($uiProc) { $startedPids += $uiProc.Id }
    $startedPids | ConvertTo-Json | Set-Content $pidFile -Encoding UTF8
    Write-Host "[OK] Запущены симулятор (PID $($simProc.Id)) и студия (PID $($uiProc.Id))." -ForegroundColor Cyan
}

switch ($Action) {
    "stop"    { Stop-Duit }
    "restart" { Start-Duit }
    default   { Start-Duit }
}