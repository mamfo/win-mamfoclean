Add-Type -AssemblyName WindowsBase, PresentationCore

$dir = Join-Path $PSScriptRoot "..\src\MamfoClean\Assets\Fonts"

$needed = @()
foreach ($range in @(@(0x41,0x5A), @(0x61,0x7A), @(0x30,0x39))) {
  for ($i = $range[0]; $i -le $range[1]; $i++) { $needed += [char]$i }
}
$extra = @(0xE0,0xE1,0xE2,0xE3,0xE7,0xE9,0xEA,0xED,0xF3,0xF4,0xF5,0xFA,0xFC,
           0xC0,0xC1,0xC2,0xC3,0xC7,0xC9,0xCA,0xCD,0xD3,0xD4,0xD5,0xDA,
           0xA9,0x2014,0x2013,0x2022,0xB7,0x2192,0x2197,0xD7,0xB0,0xAC,0xA3)
foreach ($c in $extra) { $needed += [char]$c }

foreach ($f in Get-ChildItem (Join-Path $dir "*.ttf")) {
  try {
    $gt = New-Object System.Windows.Media.GlyphTypeface($f.FullName)
    $map = $gt.CharacterToGlyphMap
    $missing = @($needed | Where-Object { -not $map.ContainsKey([int]$_) })
    $codes = ($missing | ForEach-Object { "{0:X4}" -f [int]$_ }) -join ","
    Write-Output ("{0} | family={1} | weight={2} | glyphs={3} | missing=[{4}]" -f `
      $f.Name, $gt.FamilyNames["en-us"], $gt.Weight.Weight, $map.Count, $codes)
  } catch {
    Write-Output ("{0} | ERRO: {1}" -f $f.Name, $_)
  }
}
