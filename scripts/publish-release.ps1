$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$rel = Join-Path $root "release"

Write-Host "=== 1. Cleaning old release and build artifacts ===" -ForegroundColor Cyan
Get-Process -Name "Duit.Studio","Duit.Cli","DwinKit" -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep -Milliseconds 300; if (Test-Path $rel) { Get-ChildItem $rel -Exclude "DGUS_Project","_DWIN_SET_export" -Force | Remove-Item -Recurse -Force }
New-Item -ItemType Directory -Path "$rel\bridge" -Force | Out-Null

$pubArgs = @("-c", "Release", "-r", "win-x64", "--self-contained", "true", "-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:DebugType=None", "-p:DebugSymbols=false", "--nologo")

Write-Host "=== 2. Publishing single-file executables ===" -ForegroundColor Cyan
dotnet publish "$root\Duit.Studio\Duit.Studio.csproj" @pubArgs -o $rel
dotnet publish "$root\cli\Duit.Cli\Duit.Cli.csproj" @pubArgs -o $rel
dotnet publish "$root\cli\DwinKit\DwinKit.csproj" @pubArgs -o $rel
dotnet build "$root\cli\DwinTftBridge\DwinTftBridge.csproj" -c Release --nologo

$brExe = Get-ChildItem "$root\cli\DwinTftBridge\bin\Release" -Recurse -Filter "DwinTftBridge.exe" | Select-Object -First 1
if ($brExe) { Copy-Item $brExe.FullName "$rel\bridge\DwinTftBridge.exe" -Force }

Write-Host "=== 3. Copying templates, configs and assets ===" -ForegroundColor Cyan
Copy-Item "$root\cli\Duit.Cli\Templates" "$rel\Templates" -Recurse -Force
Copy-Item "$root\config" "$rel\config" -Recurse -Force; Copy-Item "$root\projects" "$rel\projects" -Recurse -Force
Copy-Item "$root\assets" "$rel\assets" -Recurse -Force
Copy-Item "$root\registers.yaml" "$rel\registers.yaml" -Force
Remove-Item "$rel\*.pdb" -Force -ErrorAction SilentlyContinue

Write-Host "=== 4. Wiping all intermediate bin/ and obj/ folders ===" -ForegroundColor Cyan
Get-ChildItem $root -Include "bin","obj" -Recurse -Directory | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "=== DONE! Release folder contents: ===" -ForegroundColor Green
Get-ChildItem $rel | Select-Object Name, @{N="SizeMB";E={[Math]::Round($_.Length/1MB, 2)}}