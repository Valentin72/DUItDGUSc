$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root "dist"

Write-Host "=== Обновление единого релиза DUIt в $dist (с сохранением config/ и profiles/) ===" -ForegroundColor Cyan
Get-Process Duit.Studio,Duit.Cli,DwinTftBridge -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

New-Item -ItemType Directory -Force -Path "$dist/config", "$dist/profiles", "$dist/bridge" | Out-Null

# Удаляем только старые исполняемые файлы и системные шаблоны, НЕ трогая config/ и profiles/
Get-ChildItem $dist -Include *.exe,*.dll,*.pdb,*.json -File | Where-Object { $_.Name -like "Duit.*" -or $_.Name -like "Dwin*" } | Remove-Item -Force -ErrorAction SilentlyContinue
foreach ($sysDir in @("screens", "widgets", "scripts", "Templates")) {
    $p = Join-Path $dist $sysDir
    if (Test-Path $p) { Remove-Item $p -Recurse -Force }
}

dotnet publish "$root/Duit.Studio/Duit.Studio.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $dist
dotnet publish "$root/cli/Duit.Cli/Duit.Cli.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o $dist
dotnet build "$root/cli/DwinTftBridge/DwinTftBridge.csproj" -c Release
Copy-Item "$root/cli/DwinTftBridge/bin/Release/net48/DwinTftBridge.exe" "$dist/bridge/" -Force

Copy-Item "$root/registers.yaml" "$dist/" -Force
Copy-Item "$root/screens" "$dist/screens" -Recurse -Force
Copy-Item "$root/widgets" "$dist/widgets" -Recurse -Force
Copy-Item "$root/scripts" "$dist/scripts" -Recurse -Force
if (Test-Path "$root/cli/Duit.Cli/Templates") { Copy-Item "$root/cli/Duit.Cli/Templates" "$dist/Templates" -Recurse -Force }

# Инициализируем дефолтные конфиги и профили ТОЛЬКО если они ещё не существуют в dist/
$seedFiles = @(
    @{ Src = "$root/config/ui_layout.json";        Dst = "$dist/config/ui_layout.json" },
    @{ Src = "$root/config/ui_layout.json";        Dst = "$dist/profiles/ip7_default.json" },
    @{ Src = "$root/config/dwin_test_all_480.json"; Dst = "$dist/profiles/dwin_test_all_480.json" },
    @{ Src = "$root/config/dwin_rza_480.json";      Dst = "$dist/profiles/dwin_rza_480.json" }
)
foreach ($sf in $seedFiles) {
    if ((Test-Path $sf.Src) -and (-not (Test-Path $sf.Dst))) {
        Copy-Item $sf.Src $sf.Dst -Force
    }
}

$enc = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText("$dist/start_sim.bat",    "@echo off`r`ncd /d `"%~dp0`"`r`nDuit.Cli.exe modbus-sim registers.yaml 1502`r`n", $enc)
[System.IO.File]::WriteAllText("$dist/start_studio.bat", "@echo off`r`ncd /d `"%~dp0`"`r`nstart `"`" Duit.Studio.exe`r`n", $enc)
[System.IO.File]::WriteAllText("$dist/start_device.bat", "@echo off`r`ncd /d `"%~dp0`"`r`nstart `"`" Duit.Studio.exe --device`r`n", $enc)
[System.IO.File]::WriteAllText("$dist/start_all.bat",    "@echo off`r`ncd /d `"%~dp0`"`r`nstart `"DuitCli`" Duit.Cli.exe modbus-sim registers.yaml 1502`r`ntimeout /t 1 /nobreak >nul`r`nstart `"DuitStudio`" Duit.Studio.exe`r`n", $enc)

Write-Host "[OK] Релизный пакет обновлен в $dist (пользовательские config/ и profiles/ сохранены)" -ForegroundColor Green