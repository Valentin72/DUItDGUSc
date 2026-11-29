param([string]$OutFile = "repo_context.txt")
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
    "=== DUIt REPO SNAPSHOT ($(Get-Date -Format 'yyyy-MM-dd HH:mm')) ===" | Out-File $OutFile -Encoding utf8
    "`n--- GIT LOG (last 10) ---" | Out-File $OutFile -Append -Encoding utf8
    git log -n 10 --oneline 2>$null | Out-File $OutFile -Append -Encoding utf8

    "`n--- FILES TREE ---" | Out-File $OutFile -Append -Encoding utf8
    Get-ChildItem -Recurse -File | Where-Object {
        $_.FullName -notmatch '\\(\.git|bin|obj|DGUS_Project|_DWIN_SET_export|out_)\\'
    } | ForEach-Object {
        $_.FullName.Replace($root + "\", "")
    } | Out-File $OutFile -Append -Encoding utf8

    $lines = (Get-Content $OutFile).Count
    $kb = [math]::Round((Get-Item $OutFile).Length / 1KB, 1)
    Write-Host "[OK] Снимок репозитория сохранён в $OutFile (строк: $lines, размер: $kb КБ)" -ForegroundColor Green
} finally {
    Pop-Location
}