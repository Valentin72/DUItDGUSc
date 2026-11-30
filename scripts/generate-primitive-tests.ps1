$root = Split-Path -Parent $PSScriptRoot
$dir = Join-Path $root "projects\primitives"
New-Item -ItemType Directory -Path $dir -Force | Out-Null

function Save-Menu($name, $title, $rows, $cols, $widgets) {
    $doc = @{ deviceName = $name; initialNodeId = "test_main"; nodes = @(@{ id = "test_main"; title = $title; layout = @{ mode = "Grid"; rows = $rows; columns = $cols; widgets = $widgets }; softKeys = @{ Tab1 = @{ label = $name; style = "Active" } } }) }
    [IO.File]::WriteAllText((Join-Path $dir $name), ($doc | ConvertTo-Json -Depth 6), (New-Object System.Text.UTF8Encoding $false))
}

Save-Menu "01_text.json" "01. STRESS TEST: Basic.Text" 2 3 @(
    @{ widgetType = "Basic.Text"; row = 0; col = 0; parameters = @{ Text = "Align=Left`nLine 2`nLine 3"; Align = "Left"; FontSize = "14"; Color = "#0F172A" } }
    @{ widgetType = "Basic.Text"; row = 0; col = 1; parameters = @{ Text = "Align=Center`nDefault Card"; Align = "Center"; FontSize = "14"; Color = "#B45309" } }
    @{ widgetType = "Basic.Text"; row = 0; col = 2; parameters = @{ Text = "Align=Right`nRight Edge"; Align = "Right"; FontSize = "14"; Color = "#0369A1" } }
    @{ widgetType = "Basic.Text"; row = 1; col = 0; parameters = @{ Text = "Border=0 (Transparent)"; Border = "0"; FontSize = "16"; Color = "#15803D" } }
    @{ widgetType = "Basic.Text"; row = 1; col = 1; colSpan = 2; parameters = @{ Text = "WIDE HEADER (ColSpan=2, FontSize=20)"; Align = "Center"; FontSize = "20"; Color = "#1E293B" } }
)
Save-Menu "02_tag_text.json" "02. STRESS TEST: Basic.TagText" 2 3 @(
    @{ widgetType = "Basic.TagText"; row = 0; col = 0; parameters = @{ Label = "NetState (States)"; Var = "NetState"; States = "READY, RUN, FAULT, PAUSE" } }
    @{ widgetType = "Basic.TagText"; row = 0; col = 1; parameters = @{ Label = "AmpRange (States)"; Var = "AmpRange"; States = "AUTO 20A, FINE 2A, OVLD" } }
    @{ widgetType = "Basic.TagText"; row = 0; col = 2; parameters = @{ Label = "Voltage (F0)"; Var = "Voltage"; Unit = "V"; Format = "F0" } }
    @{ widgetType = "Basic.TagText"; row = 1; col = 0; parameters = @{ Label = "Voltage (F1)"; Var = "Voltage"; Unit = "V"; Format = "F1" } }
    @{ widgetType = "Basic.TagText"; row = 1; col = 1; parameters = @{ Label = "Current (F2)"; Var = "Current"; Unit = "A"; Format = "F2" } }
    @{ widgetType = "Basic.TagText"; row = 1; col = 2; parameters = @{ Label = "Frequency (F3)"; Var = "Frequency"; Unit = "Hz"; Format = "F3" } }
)
Save-Menu "03_artistic_var.json" "03. STRESS TEST: Basic.ArtisticVar" 3 3 @(
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 0; colSpan = 2; parameters = @{ Label = "SET VOLTAGE (TEST)"; Var = "Voltage"; Unit = "V"; Min = "0"; Max = "300"; Step = "12.5" } }
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 2; parameters = @{ Label = "SET CURRENT (TEST)"; Var = "Current"; Unit = "A"; Min = "0"; Max = "20"; Step = "1.5" } }
    @{ widgetType = "Basic.ArtisticVar"; row = 0; col = 0; rowSpan = 2; colSpan = 2; parameters = @{ Label = "LARGE VOLTAGE (3+2)"; Var = "Voltage"; Unit = "V"; IntDigits = "3"; FracDigits = "2" } }
    @{ widgetType = "Basic.ArtisticVar"; row = 0; col = 2; parameters = @{ Label = "CURRENT (2+2)"; Var = "Current"; Unit = "A"; IntDigits = "2"; FracDigits = "2" } }
    @{ widgetType = "Basic.ArtisticVar"; row = 1; col = 2; parameters = @{ Label = "RESISTANCE (4+1)"; Var = "Resistance"; Unit = "Ohm"; IntDigits = "4"; FracDigits = "1" } }
)
Save-Menu "04_spinbox.json" "04. STRESS TEST: Basic.SpinBox" 2 2 @(
    @{ widgetType = "Basic.SpinBox"; row = 0; col = 0; parameters = @{ Label = "Umax (Step 10)"; Var = "UmaxLimit"; Unit = "V"; Min = "100"; Max = "300"; Step = "10" } }
    @{ widgetType = "Basic.SpinBox"; row = 0; col = 1; parameters = @{ Label = "Imax (Step 0.5)"; Var = "ImaxLimit"; Unit = "A"; Min = "1"; Max = "20"; Step = "0.5"; FracDigits = "1" } }
    @{ widgetType = "Basic.SpinBox"; row = 1; col = 0; parameters = @{ Label = "Backlight (Step 5)"; Var = "Backlight"; Unit = "%"; Min = "10"; Max = "100"; Step = "5"; FracDigits = "0" } }
    @{ widgetType = "Basic.SpinBox"; row = 1; col = 1; parameters = @{ Label = "PsuSet (Step 1)"; Var = "PsuVoltageSet"; Unit = "V"; Min = "0"; Max = "250"; Step = "1" } }
)
Save-Menu "05_num_input.json" "05. STRESS TEST: Basic.NumInput" 2 2 @(
    @{ widgetType = "Basic.NumInput"; row = 0; col = 0; parameters = @{ Label = "Umax (Frac=1)"; Var = "UmaxLimit"; Unit = "V"; Min = "0"; Max = "300"; IntDigits = "3"; FracDigits = "1" } }
    @{ widgetType = "Basic.NumInput"; row = 0; col = 1; parameters = @{ Label = "Imax (Frac=2)"; Var = "ImaxLimit"; Unit = "A"; Min = "0"; Max = "20"; IntDigits = "2"; FracDigits = "2" } }
    @{ widgetType = "Basic.NumInput"; row = 1; col = 0; parameters = @{ Label = "Backlight (Frac=0)"; Var = "Backlight"; Unit = "%"; Min = "10"; Max = "100"; IntDigits = "3"; FracDigits = "0" } }
    @{ widgetType = "Basic.NumInput"; row = 1; col = 1; parameters = @{ Label = "Signed (-100..100)"; Var = "PsuVoltageSet"; Unit = "V"; Min = "-100"; Max = "100"; IntDigits = "3"; FracDigits = "1" } }
)
Save-Menu "06_button.json" "06. STRESS TEST: Basic.Button" 3 3 @(
    @{ widgetType = "Basic.TagText"; row = 2; col = 0; parameters = @{ Label = "UmaxLimit (V)"; Var = "UmaxLimit"; Unit = "V"; Format = "F1" } }
    @{ widgetType = "Basic.TagText"; row = 2; col = 1; parameters = @{ Label = "PsuEnabled"; Var = "PsuEnabled"; States = "OFF (0), ON (1)" } }
    @{ widgetType = "Basic.TagText"; row = 2; col = 2; parameters = @{ Label = "AmpRange"; Var = "AmpRange"; States = "AUTO (0), FINE (1), OVLD (2)" } }
    @{ widgetType = "Basic.Button"; row = 0; col = 0; parameters = @{ Label = "StepTag +5V"; Action = "StepTag"; Param = "UmaxLimit:5"; Style = "Accent" } }
    @{ widgetType = "Basic.Button"; row = 0; col = 1; parameters = @{ Label = "StepTag -5V"; Action = "StepTag"; Param = "UmaxLimit:-5"; Style = "Default" } }
    @{ widgetType = "Basic.Button"; row = 0; col = 2; parameters = @{ Label = "ToggleTag (0/1)"; Action = "ToggleTag"; Param = "PsuEnabled"; Style = "Active" } }
    @{ widgetType = "Basic.Button"; row = 1; col = 0; parameters = @{ Label = "CycleTag (3 modes)"; Action = "CycleTag"; Param = "AmpRange:3"; Style = "Default" } }
    @{ widgetType = "Basic.Button"; row = 1; col = 1; parameters = @{ Label = "SetTag Umax=230"; Action = "SetTag"; Param = "UmaxLimit=230"; Style = "Accent" } }
    @{ widgetType = "Basic.Button"; row = 1; col = 2; parameters = @{ Label = "EMERGENCY STOP"; Action = "SetTag"; Param = "PsuEnabled=0"; Style = "Danger" } }
)
Save-Menu "07_gauge.json" "07. STRESS TEST: Basic.Gauge" 3 3 @(
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 0; colSpan = 2; parameters = @{ Label = "INPUT VOLTAGE (0..300V)"; Var = "Voltage"; Unit = "V"; Min = "0"; Max = "300"; Step = "25" } }
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 2; parameters = @{ Label = "INPUT CURRENT (0..20A)"; Var = "Current"; Unit = "A"; Min = "0"; Max = "20"; Step = "2" } }
    @{ widgetType = "Basic.Gauge"; row = 0; col = 0; rowSpan = 2; colSpan = 2; parameters = @{ Label = "MAIN VOLTAGE GAUGE"; Var = "Voltage"; Unit = "V"; Min = "0"; Max = "300" } }
    @{ widgetType = "Basic.Gauge"; row = 0; col = 2; parameters = @{ Label = "CURRENT"; Var = "Current"; Unit = "A"; Min = "0"; Max = "20" } }
    @{ widgetType = "Basic.Gauge"; row = 1; col = 2; parameters = @{ Label = "FREQUENCY"; Var = "Frequency"; Unit = "Hz"; Min = "45"; Max = "65" } }
)
Save-Menu "08_dial.json" "08. STRESS TEST: Basic.Dial (0x5A06)" 3 2 @(
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 0; parameters = @{ Label = "ROTATE VOLTAGE DIAL (0..300V)"; Var = "Voltage"; Unit = "V"; Min = "0"; Max = "300"; Step = "30" } }
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 1; parameters = @{ Label = "ROTATE CURRENT DIAL (0..20A)"; Var = "Current"; Unit = "A"; Min = "0"; Max = "20"; Step = "2" } }
    @{ widgetType = "Basic.Dial"; row = 0; col = 0; parameters = @{ Label = "Sweep -90..+90"; Var = "Voltage"; Unit = "V"; Min = "0"; Max = "300"; AngleStart = "-90"; AngleEnd = "90" } }
    @{ widgetType = "Basic.Dial"; row = 0; col = 1; parameters = @{ Label = "Sweep -135..+135"; Var = "Current"; Unit = "A"; Min = "0"; Max = "20"; AngleStart = "-135"; AngleEnd = "135" } }
    @{ widgetType = "Basic.Dial"; row = 1; col = 0; parameters = @{ Label = "Sweep 0..180"; Var = "Backlight"; Unit = "%"; Min = "0"; Max = "100"; AngleStart = "0"; AngleEnd = "180" } }
    @{ widgetType = "Basic.Dial"; row = 1; col = 1; parameters = @{ Label = "Sweep -150..+150"; Var = "Frequency"; Unit = "Hz"; Min = "45"; Max = "65"; AngleStart = "-150"; AngleEnd = "150" } }
)
Save-Menu "09_progress.json" "09. STRESS TEST: Basic.Progress (0x5A02)" 4 2 @(
    @{ widgetType = "Basic.SpinBox"; row = 3; col = 0; parameters = @{ Label = "SET BACKLIGHT (0..100%)"; Var = "Backlight"; Unit = "%"; Min = "0"; Max = "100"; Step = "10"; FracDigits = "0" } }
    @{ widgetType = "Basic.SpinBox"; row = 3; col = 1; parameters = @{ Label = "SET VOLTAGE (0..300V)"; Var = "Voltage"; Unit = "V"; Min = "0"; Max = "300"; Step = "30" } }
    @{ widgetType = "Basic.Progress"; row = 0; col = 0; parameters = @{ Label = "Backlight 0..100%"; Var = "Backlight"; Max = "100" } }
    @{ widgetType = "Basic.Progress"; row = 0; col = 1; parameters = @{ Label = "Current 0..20A"; Var = "Current"; Max = "20" } }
    @{ widgetType = "Basic.Progress"; row = 1; col = 0; colSpan = 2; parameters = @{ Label = "WIDE VOLTAGE BAR (0..300V)"; Var = "Voltage"; Max = "300" } }
    @{ widgetType = "Basic.Progress"; row = 2; col = 0; colSpan = 2; parameters = @{ Label = "WIDE POWER SET BAR (0..250V)"; Var = "PsuVoltageSet"; Max = "250" } }
)
Save-Menu "10_drag_slider.json" "10. STRESS TEST: Basic.DragSlider (0x5A02+0xFE03)" 2 2 @(
    @{ widgetType = "Basic.DragSlider"; row = 0; col = 0; parameters = @{ Label = "Voltage Set (0..300V)"; Var = "PsuVoltageSet"; Min = "0"; Max = "300" } }
    @{ widgetType = "Basic.DragSlider"; row = 0; col = 1; parameters = @{ Label = "Offset Range (50..250V)"; Var = "UmaxLimit"; Min = "50"; Max = "250" } }
    @{ widgetType = "Basic.DragSlider"; row = 1; col = 0; colSpan = 2; parameters = @{ Label = "FULL WIDTH BRIGHTNESS SLIDER (10..100%)"; Var = "Backlight"; Min = "10"; Max = "100" } }
)
Save-Menu "11_icon_var_bit.json" "11. STRESS TEST: Basic.IconVar & Basic.BitIcon" 3 3 @(
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 0; parameters = @{ Label = "BITS MASK (0..7)"; Var = "OhmStatus"; Min = "0"; Max = "7"; Step = "1"; FracDigits = "0" } }
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 1; parameters = @{ Label = "AMP RANGE (0..2)"; Var = "AmpRange"; Min = "0"; Max = "2"; Step = "1"; FracDigits = "0" } }
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 2; parameters = @{ Label = "NET STATE (0..3)"; Var = "NetState"; Min = "0"; Max = "3"; Step = "1"; FracDigits = "0" } }
    @{ widgetType = "Basic.BitIcon"; row = 0; col = 0; parameters = @{ Label = "Status Bit 0"; Var = "OhmStatus"; Bit = "0" } }
    @{ widgetType = "Basic.BitIcon"; row = 0; col = 1; parameters = @{ Label = "Status Bit 1"; Var = "OhmStatus"; Bit = "1" } }
    @{ widgetType = "Basic.BitIcon"; row = 0; col = 2; parameters = @{ Label = "Status Bit 2"; Var = "OhmStatus"; Bit = "2" } }
    @{ widgetType = "Basic.IconVar"; row = 1; col = 0; parameters = @{ Label = "2 States"; Var = "PsuEnabled"; States = "OFF, ON" } }
    @{ widgetType = "Basic.IconVar"; row = 1; col = 1; parameters = @{ Label = "3 States"; Var = "AmpRange"; States = "AUTO, FINE, OVERLOAD" } }
    @{ widgetType = "Basic.IconVar"; row = 1; col = 2; parameters = @{ Label = "4 States"; Var = "NetState"; States = "OK, LOW, HIGH, OPEN" } }
)
Save-Menu "12_curve_scroll.json" "12. STRESS TEST: Basic.Curve & Basic.ScrollText" 3 2 @(
    @{ widgetType = "Basic.Curve"; row = 0; col = 0; rowSpan = 2; parameters = @{ Label = "OSCILLOSCOPE CH0"; Channel = "0" } }
    @{ widgetType = "Basic.Curve"; row = 0; col = 1; rowSpan = 2; parameters = @{ Label = "OSCILLOSCOPE CH1"; Channel = "1" } }
    @{ widgetType = "Basic.ScrollText"; row = 2; col = 0; parameters = @{ Text = "Slow Scroll Speed=1 (0x5A07)"; Speed = "1" } }
    @{ widgetType = "Basic.ScrollText"; row = 2; col = 1; parameters = @{ Text = "Fast Scroll Speed=5 (0x5A07) - Realtime Banner!"; Speed = "5" } }
)
Save-Menu "13_clock_qr.json" "13. STRESS TEST: Basic.Clock & Basic.QrCode" 3 2 @(
    @{ widgetType = "Basic.SpinBox"; row = 2; col = 0; colSpan = 2; parameters = @{ Label = "CHANGE QR VALUE (VOLTAGE)"; Var = "Voltage"; Unit = "V"; Min = "0"; Max = "300"; Step = "15" } }
    @{ widgetType = "Basic.Clock"; row = 0; col = 0; parameters = @{ Format = "dd.MM.yyyy HH:mm:ss" } }
    @{ widgetType = "Basic.Clock"; row = 1; col = 0; parameters = @{ Format = "HH:mm:ss" } }
    @{ widgetType = "Basic.QrCode"; row = 0; col = 1; parameters = @{ Var = "Voltage"; Text = "https://github.com" } }
    @{ widgetType = "Basic.QrCode"; row = 1; col = 1; parameters = @{ Var = "Current"; Text = "DWIN_T5L_DGUS2_TEST" } }
)

$files = Get-ChildItem $dir -Filter "*.json" | Sort-Object Name
Write-Host "Total generated test menus:" $files.Count -ForegroundColor Cyan
foreach ($f in $files) {
    $out = Join-Path $root "release\_test_out\$($f.BaseName)\DWIN_SET"
    $res = & (Join-Path $root "release\DwinKit.exe") gen $f.FullName (Join-Path $root "registers.yaml") $out 1024 600 --native | Select-String "VERIFY"
    Write-Host ("{0,-24} -> {1}" -f $f.Name, $res)
}