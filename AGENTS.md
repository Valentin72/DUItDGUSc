# DUItDGUSc — AI Assistant Architectural Context

## 1. Project Overview
**DUItDGUSc** (Dream UI Toolkit → DWIN DGUS II Converter) is a cross-platform HMI studio (Avalonia UI, .NET 10) and CLI compiler for **DWIN T5L / DGUS II** displays.
A declarative UI layout in human-readable YAML/JSON paired with a register map (`registers.yaml`) compiles into:
- **PC Desktop Simulator** (`1024×600` interactive runtime with telemetry simulation).
- **DWIN T5L / DGUS II Firmware Package (`DWIN_SET`):** `13TouchFile.bin`, `14ShowFile.bin`, `32.icl`, `40.icl`, `0_DWIN_ASC.HZK`, `T5LCFG.CFG`, plus native `DWprj.hmi` and `TFT/*.tft` files for official DGUS Tool.
- **Live Serial Mirror:** Real-time synchronization of page switches (`0x0084`) and `VP` registers over RS-485 / UART (`115200 baud`).

## 2. Repository Structure
- `Duit.Core/` — configuration models (`AppUiConfiguration`), menu state machine (`MenuNavigator`), Modbus tag layer, YAML-to-JSON compiler (`MenuCompiler`), widget decomposer (`DwinWidgetDecomposer`), and deterministic binary generators (`DwinJpegEncoder`, `DwinFontHzkWriter`, `DwinDgusProjectWriter`).
- `Duit.Studio/` — Avalonia UI (.NET 10) visual workbench: Grid/Free screen designer, text-to-menu importer (`MenuTextImporter`), menu transition graph, live serial mirror service (`DwinSerialMirrorService`), and bilingual UI (`EN / RU` via `StudioLocalization`).
- `cli/Duit.Cli/` — CLI pipeline (`build`, `decompile`, `lint`, `gen-regs`, `export-dwin`, `modbus-sim`).
- `cli/DwinKit/` — low-level binary generator and verifier for DWIN T5L structures (`selftest`, `gen`, `verify`).
- `cli/DwinTftBridge/` — `.NET Framework 4.8 (win-x86)` bridge for populating native `TFT/*.tft` files compatible with DGUS Tool V7.647.
- `config/`, `screens/`, `widgets/`, `assets/` — YAML/JSON screen definitions, demo projects (`DMG10600K070_03WN` `1024×600`), and graphical assets.
- `scripts/` — PowerShell automation scripts (`build-all.ps1`, `export-dwin.ps1`, `inspect-repo.ps1`, `clean.ps1`).

## 3. Critical Engineering Rules (Do Not Violate!)
1. **JPEG Format for DWIN T5L:** Hardware T5L decoders require classic **Windows GDI+ Baseline JFIF** (`DwinJpegEncoder` in `Duit.Core/dwin/`). Use `SkiaSharp` JPEG encoding strictly as a fallback on Linux/macOS.
2. **Font `0_DWIN_ASC.HZK`:** Never commit this binary to Git; generate it programmatically via `DwinFontHzkWriter` (60 sizes `W=4..64`, `H=2*W`, 128 ASCII glyphs, exact size `3,082,752` bytes).
3. **File Encoding:** Save all `.cs`, `.yaml`, `.json`, `.md`, and `.ps1` files strictly as **UTF-8 without BOM**.
4. **Target Platform for `DwinTftBridge`:** Must remain `net48` / `win-x86` for binary compatibility with DGUS Tool V7.647.

## 4. DWINOS T5L Modbus RTU & Live Mirror Protocol
- **Write Function:** Use **only Modbus function `0x10`** (even for a single register: `01 10 Hi Lo 00 01 02 ValHi ValLo`), as `0x06` returns exception `0x86 0x01` on standard DWINOS firmware.
- **Valid `VP` Address Range:** **`0x0000 .. 0x7FFF`** (addresses `>= 0x8000` trigger exception `0x90 0x01`). Local UI control variables are mapped to **`0x7800 .. 0x783A`**.
- **Page Switching:** Write `5A 01 00 <PageId>` to `VP 0x0084`.

## 5. Rendering & `DWIN_SET` Parity Rules
- **Card States (`Basic.TagText` with `States=...`):** Render state text sprites into `40.icl` (`Show00VariableIcon`); do not bake frame `0` into background `32.icl` to prevent ghosting.
- **Selector Buttons (`DwinConv.DynamicIcons.cs`):** Render inline option lists (`opt1; opt2; ...`) with amber highlight (`Theme.PrimaryInk`) on dark card background (`Theme.CardBg`).
- **Video Player (`Basic.Video`):** `VideoIclWriter.cs` generates `<VideoId>.icl` with X9 JPEG frames; `Show0AVideo` emits `0x5A31` into `14ShowFile.bin` and initializes `22_Config.bin` with `5A 01 00 <VideoId> 00 00`.

## 6. Quick Commands
- Build entire solution: `pwsh -File scripts/build-all.ps1`
- Export `DGUS_Project` + `DWIN_SET` (`1024×600`): `pwsh -File scripts/export-dwin.ps1 -Menu config/dwin_dmg10600k070_1024x600.json -Width 1024 -Height 600`
- Run Studio: `dotnet run --project Duit.Studio/Duit.Studio.csproj`