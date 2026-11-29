$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    Get-ChildItem -Recurse -Directory -Include bin,obj | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -Recurse -Force DGUS_Project, _DWIN_SET_export, DWIN_SET, DWIN_SET_kit, repo_context.txt -ErrorAction SilentlyContinue
    Write-Host "[OK] Временные файлы сборки и экспорта удалены." -ForegroundColor Green
} finally {
    Pop-Location
}