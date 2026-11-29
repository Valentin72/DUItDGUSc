param([string]$Config = "Release")
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    Write-Host "=== [1/3] Сборка решения и DwinTftBridge ($Config) ===" -ForegroundColor Cyan
    dotnet build -c $Config
    Write-Host "=== [2/3] Сборка DwinKit ($Config) ===" -ForegroundColor Cyan
    dotnet build cli/DwinKit/DwinKit.csproj -c $Config
    Write-Host "=== [3/3] Сборка CLI ($Config) ===" -ForegroundColor Cyan
    $cliProj = Get-ChildItem cli -Recurse -Filter "*Cli.csproj" | Select-Object -First 1
    if ($cliProj) { dotnet build $cliProj.FullName -c $Config }
    Write-Host "[OK] Все компоненты DUIt успешно собраны." -ForegroundColor Green
} finally {
    Pop-Location
}