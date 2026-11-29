@echo off
cd /d "%~dp0"
dotnet run --project cli/Duit.Cli/Duit.Cli.csproj -- modbus-sim registers.yaml 1502
