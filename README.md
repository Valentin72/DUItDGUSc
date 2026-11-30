# DUItDGUSc

**Dream User Interface Toolkit -> DWIN DGUS II HMI Project Converter**

## Project Structure

```text
DUItDGUSc/
├── Duit.Core/                     # Core library: models, VP register map, parsers, exporters
├── Duit.Studio/                   # Avalonia visual studio (simulator + layout/menu editor)
├── cli/
│   ├── Duit.Cli/                  # CLI converter and built-in Modbus TCP/RTU simulator
│   ├── DwinKit/                   # DWIN_SET binary compiler (13/14/32/40/CFG) & verifier
│   └── DwinTftBridge/             # Native DGUS Tool project bridge (DWprj.hmi / TFT/*.tft)
├── projects/
│   ├── demo_1024x600/             # 5-page reference demo project (DMG10600K070_03WN)
│   └── primitives/                # 13 dedicated stress-test projects for every DWIN widget
├── scripts/
│   ├── publish-release.ps1        # Builds standalone single-file EXEs into release/ & cleans bin/obj
│   └── generate-primitive-tests.ps1 # Generates & verifies all 13 primitive test projects
├── config/                        # Base screen and theme configurations
├── assets/                        # Icons, diagrams, and graphic assets
├── docs/                          # Documentation, screenshots, and MCU header (duit_regs.h)
└── registers.yaml                 # Single source of truth for Modbus & DWIN VP registers
```

## 13 Primitive Stress-Test Projects (`projects/primitives/`)

1. `01_text.json` — `Basic.Text` (`Align=Left/Center/Right`, multiline, `Border=0`, font sizes)
2. `02_tag_text.json` — `Basic.TagText` (`States` text sprites & `F0..F3` numeric formatting)
3. `03_artistic_var.json` — `Basic.ArtisticVar` (`0x5A03`, multi-span sizes and integer/fraction digits)
4. `04_spinbox.json` — `Basic.SpinBox` (`0xFE02`, `-/+` incremental step & bounds)
5. `05_num_input.json` — `Basic.NumInput` (`0xFE00`, popup keypad, decimal & signed ranges)
6. `06_button.json` — `Basic.Button` (`StepTag`, `ToggleTag`, `CycleTag`, `SetTag`, button styles)
7. `07_gauge.json` — `Basic.Gauge` (arc scales across different aspect ratios)
8. `08_dial.json` — `Basic.Dial` (`0x5A06`, needle rotation sweep angles)
9. `09_progress.json` — `Basic.Progress` (`0x5A02`, horizontal progress bars)
10. `10_drag_slider.json` — `Basic.DragSlider` (`0x5A02 + 0xFE03`, touch sliders with min/max offsets)
11. `11_icon_var_bit.json` — `Basic.IconVar` & `Basic.BitIcon` (`0x5A00` / `0x5A05`, bit flags & state badges)
12. `12_curve_scroll.json` — `Basic.Curve` (`0x5A20`, oscilloscope) & `Basic.ScrollText` (`0x5A07`, marquee)
13. `13_clock_qr.json` — `Basic.Clock` (`0x5A13`, RTC text clock) & `Basic.QrCode` (`0x5A06`, QR code)

## Build Single-File Release & Run

```powershell
# Build standalone single-file EXEs in release/ and remove all intermediate bin/ and obj/:
pwsh -File scripts/publish-release.ps1

# Launch visual studio:
.\release\Duit.Studio.exe
```

## Hardware Preview

![DWIN DMG10600K070_03WN Real Hardware](https://github.com)

## License

MIT License — see [LICENSE](LICENSE).