param(
    [string]$Menu = "screens/rza_mimic_free.yaml",
    [int]$Width = 1024,
    [int]$Height = 600,
    [string]$Regs = "registers.yaml"
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    Write-Host "=== Генерация DGUS_Project + DWIN_SET ($Width x $Height) ===" -ForegroundColor Cyan
    dotnet run --project cli/DwinKit -c Release -- gen $Menu $Regs _DWIN_SET_export $Width $Height --native
    $imgDir = Join-Path $root "DGUS_Project\image"
    New-Item -ItemType Directory -Path $imgDir -Force | Out-Null
    Copy-Item (Join-Path $root "DGUS_Project\*_page.jpg") $imgDir -Force
    Write-Host "[OK] Готово: DGUS_Project\DWprj.hmi и DGUS_Project\DWIN_SET" -ForegroundColor Green
} finally {
    Pop-Location
}