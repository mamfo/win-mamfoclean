# Gera o .ico e o .png da marca mamfo.net a partir da geometria do logo-mark.svg.
# Corre com o Windows PowerShell (STA) - não precisa de nada instalado.

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName WindowsBase, PresentationCore

$outDir = Join-Path $PSScriptRoot "..\src\MamfoClean\Assets"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function New-LogoBrushes {
    $grad = New-Object System.Windows.Media.LinearGradientBrush
    $grad.StartPoint = New-Object System.Windows.Point(0, 0)
    $grad.EndPoint = New-Object System.Windows.Point(1, 1)
    $grad.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.ColorConverter]::ConvertFromString("#2E6BFF"), 0.0)))
    $grad.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.ColorConverter]::ConvertFromString("#0B3FC0"), 0.5)))
    $grad.GradientStops.Add((New-Object System.Windows.Media.GradientStop([System.Windows.Media.ColorConverter]::ConvertFromString("#FF6A00"), 1.0)))

    $gloss = New-Object System.Windows.Media.LinearGradientBrush
    $gloss.StartPoint = New-Object System.Windows.Point(0, 0)
    $gloss.EndPoint = New-Object System.Windows.Point(0, 1)
    $c1 = [System.Windows.Media.ColorConverter]::ConvertFromString("#59FFFFFF")
    $c2 = [System.Windows.Media.ColorConverter]::ConvertFromString("#00FFFFFF")
    $gloss.GradientStops.Add((New-Object System.Windows.Media.GradientStop($c1, 0.0)))
    $gloss.GradientStops.Add((New-Object System.Windows.Media.GradientStop($c2, 0.55)))

    return @($grad, $gloss)
}

function Render-Logo([int]$size) {
    $visual = New-Object System.Windows.Media.DrawingVisual
    $dc = $visual.RenderOpen()

    $scale = $size / 64.0
    $dc.PushTransform((New-Object System.Windows.Media.ScaleTransform($scale, $scale)))

    $brushes = New-LogoBrushes
    $rect = New-Object System.Windows.Media.RectangleGeometry((New-Object System.Windows.Rect(2, 2, 60, 60)), 17, 17)

    $dc.DrawGeometry($brushes[0], $null, $rect)
    $dc.DrawGeometry($brushes[1], $null, $rect)

    $path = [System.Windows.Media.PathGeometry]::Parse("M18 45 V22 L32 37 L46 22 V45")
    $pen = New-Object System.Windows.Media.Pen([System.Windows.Media.Brushes]::White, 7)
    $pen.StartLineCap = [System.Windows.Media.PenLineCap]::Round
    $pen.EndLineCap = [System.Windows.Media.PenLineCap]::Round
    $pen.LineJoin = [System.Windows.Media.PenLineJoin]::Round
    $dc.DrawGeometry($null, $pen, $path)

    $dc.Pop()
    $dc.Close()

    $bitmap = New-Object System.Windows.Media.Imaging.RenderTargetBitmap($size, $size, 96, 96, [System.Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)

    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($bitmap))

    $stream = New-Object System.IO.MemoryStream
    $encoder.Save($stream)
    $bytes = $stream.ToArray()
    $stream.Dispose()
    return ,$bytes   # virgula: evita que o PowerShell desembrulhe cada byte
}

function New-Ico([string]$path, [int[]]$sizes) {
    $pngs = @()
    foreach ($s in $sizes) { $pngs += ,@{ Size = $s; Data = (Render-Logo $s) } }

    $count = $pngs.Count
    $headerSize = 6 + (16 * $count)

    $ms = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter($ms)
    $bw.Write([uint16]0)          # reserved
    $bw.Write([uint16]1)          # type = icon
    $bw.Write([uint16]$count)

    $offset = $headerSize
    foreach ($p in $pngs) {
        $dim = if ($p.Size -ge 256) { 0 } else { [byte]$p.Size }
        $bw.Write([byte]$dim)     # width
        $bw.Write([byte]$dim)     # height
        $bw.Write([byte]0)        # colors
        $bw.Write([byte]0)        # reserved
        $bw.Write([uint16]1)      # planes
        $bw.Write([uint16]32)     # bits per pixel
        $bw.Write([uint32]$p.Data.Length)
        $bw.Write([uint32]$offset)
        $offset += $p.Data.Length
    }

    foreach ($p in $pngs) { $bw.Write($p.Data) }
    $bw.Flush()

    [System.IO.File]::WriteAllBytes($path, $ms.ToArray())
    $bw.Dispose()
    $ms.Dispose()
}

$icoPath = Join-Path $outDir "mamfo.ico"
New-Ico $icoPath @(256, 128, 64, 48, 32, 16)
Write-Output ("ICO: {0} ({1} bytes)" -f $icoPath, (Get-Item $icoPath).Length)

$pngPath = Join-Path $PSScriptRoot "..\logo.png"
$png = Render-Logo 512
[System.IO.File]::WriteAllBytes($pngPath, $png)
Write-Output ("PNG: {0} ({1} bytes)" -f $pngPath, $png.Length)
