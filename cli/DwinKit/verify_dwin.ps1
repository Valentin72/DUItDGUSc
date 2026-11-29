param([string]$Dir = "DWIN_SET_kit", [switch]$Build)
$ErrorActionPreference = "Stop"
$fail = 0
function Chk($name, $ok, $detail = "") {
  Write-Host ("{0}  {1}  {2}" -f ($(if ($ok) { "PASS" } else { "FAIL" }), $name, $detail))
  if (-not $ok) { $script:fail++ }
}
function U16($b, $o) { return ($b[$o] * 256 + $b[$o + 1]) }
function U32($b, $o) { return ([uint32]$b[$o] * 16777216 + [uint32]$b[$o+1] * 65536 + [uint32]$b[$o+2] * 256 + $b[$o+3]) }
function Crc16($b, $from) {
  $c = 0xFFFF
  for ($i = $from; $i -lt $b.Length; $i++) {
    $c = $c -bxor $b[$i]
    for ($k = 0; $k -lt 8; $k++) {
      if ($c -band 1) { $c = (($c -shr 1) -bxor 0xA001) } else { $c = $c -shr 1 }
    }
  }
  return $c -band 0xFFFF
}
if ($Build) {
  dotnet build cli/DwinKit/DwinKit.csproj -v q --nologo
  Chk "dotnet build (ловит съеденные [0])" ($LASTEXITCODE -eq 0)
  dotnet run --project cli/DwinKit/DwinKit.csproj -- selftest
  Chk "selftest" ($LASTEXITCODE -eq 0)
}
# детектор повреждённых индексаторов в исходниках (b != 0x.. без [i])
$bad = Select-String -Path "cli/DwinKit/*.cs" -Pattern '\bb\s*!=\s*0x|\br\s*!=\s*0x|\.AsSpan\([^)]*\)\s*!=' -ErrorAction SilentlyContinue
Chk "no eaten indexers" ($null -eq $bad)
$b14 = [IO.File]::ReadAllBytes("$Dir/14ShowFile.bin")
Chk "14 magic" ($b14[0] -eq 0x14)
$pages = U16 $b14 8
$recs = 0; $offOk = $true
for ($p = 0; $p -lt $pages; $p++) {
  $e = U32 $b14 (0x10 + $p * 4); $cnt = $e -shr 24; $off = $e -band 0xFFFFFF
  if ($cnt -gt 0 -and $off -lt 0x4000) { $offOk = $false }
  for ($i = 0; $i -lt $cnt; $i++) {
    $pos = $off + $i * 32
    if ($b14[$pos] -ne 0x5A) { $offOk = $false }
    $lw = U16 $b14 ($pos + 4)
    if ($lw * 2 -gt 26) { $offOk = $false }
    $recs++
  }
}
Chk "14 table+records" $offOk "pages=$pages recs=$recs"
$b13 = [IO.File]::ReadAllBytes("$Dir/13TouchFile.bin")
Chk "13 terminator" ($b13[$b13.Length-2] -eq 0xFF -and $b13[$b13.Length-1] -eq 0xFF)
$i = 0; $t = 0
while ($i + 16 -le $b13.Length) {
  if ($b13[$i] -eq 0xFF -and $b13[$i+1] -eq 0xFF) { break }
  $is16 = ($b13[$i+12] -eq 0xFF -and $b13[$i+13] -eq 0 -and $b13[$i+14] -eq 0 -and $b13[$i+15] -eq 0)
  $i += $(if ($is16) { 16 } else { 32 }); $t++
}
Chk "13 walk" ($i + 2 -eq $b13.Length) "touches=$t"
foreach ($f in @("32.icl", "40.icl")) {
  $p = "$Dir/$f"
  if (Test-Path $p) {
    $b = [IO.File]::ReadAllBytes($p)
    $stored = $b[6] + $b[7] * 256
    Chk "$f crc" ($stored -eq (Crc16 $b 8))
    Chk "$f magic" ([Text.Encoding]::ASCII.GetString($b, 0, 6) -eq "DGUS_3")
  }
}
$cfg = [IO.File]::ReadAllBytes("$Dir/T5LCFG.CFG")
Chk "cfg 46B magic" ($cfg.Length -eq 46 -and $cfg[0] -eq 0x54 -and $cfg[3] -eq 0x43)
Write-Host $(if ($fail -eq 0) { "[PS VERIFY OK]" } else { "[PS VERIFY FAIL] $fail" })
exit $(if ($fail -eq 0) { 0 } else { 2 })