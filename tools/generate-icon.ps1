# Generates the original KCD Neural Edition application icon (resources/icons/app.ico and app.png).
# Pure System.Drawing drawing; no external assets. Requires Windows PowerShell 5.1+ / PowerShell 7 on Windows.
param([string]$OutDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'resources\icons'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
if (-not (Test-Path $OutDirectory)) { New-Item -ItemType Directory -Path $OutDirectory -Force | Out-Null }

function New-RoundedRectPath([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function Render-Icon([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = [float]$size
    $gold = [System.Drawing.Color]::FromArgb(255, 212, 175, 55)
    $goldLight = [System.Drawing.Color]::FromArgb(255, 236, 205, 100)

    # Graphite rounded square
    $path = New-RoundedRectPath ($s * 0.045) ($s * 0.045) ($s * 0.91) ($s * 0.91) ($s * 0.20)
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0, 0), (New-Object System.Drawing.PointF $s, $s), ([System.Drawing.Color]::FromArgb(255, 40, 44, 52)), ([System.Drawing.Color]::FromArgb(255, 16, 18, 22))
    $g.FillPath($bgBrush, $path)
    $borderPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 74, 82, 94)), ([float]($s * 0.018))
    $g.DrawPath($borderPen, $path)

    # Gold neural ring
    $ringPen = New-Object System.Drawing.Pen $gold, ([float]($s * 0.045))
    $m = $s * 0.27
    $g.DrawEllipse($ringPen, $m, $m, $s - 2 * $m, $s - 2 * $m)
    $innerPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(120, 156, 127, 42)), ([float]($s * 0.018))
    $m2 = $s * 0.335
    $g.DrawEllipse($innerPen, $m2, $m2, $s - 2 * $m2, $s - 2 * $m2)

    # Neural nodes on the ring
    $nodeBrush = New-Object System.Drawing.SolidBrush $goldLight
    $nodes = @(@(0.5, 0.18), @(0.80, 0.66), @(0.20, 0.66))
    $nr = $s * 0.045
    foreach ($n in $nodes) { $g.FillEllipse($nodeBrush, [float]($n[0] * $s - $nr), [float]($n[1] * $s - $nr), [float]($nr * 2), [float]($nr * 2)) }
    $linkPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(150, 212, 175, 55)), ([float]($s * 0.022))
    $g.DrawLine($linkPen, [float](0.5 * $s), [float](0.18 * $s), [float](0.80 * $s), [float](0.66 * $s))
    $g.DrawLine($linkPen, [float](0.5 * $s), [float](0.18 * $s), [float](0.20 * $s), [float](0.66 * $s))
    $g.DrawLine($linkPen, [float](0.20 * $s), [float](0.66 * $s), [float](0.80 * $s), [float](0.66 * $s))

    # Stylised K
    $fontSize = [float]($s * 0.34)
    $font = New-Object System.Drawing.Font 'Segoe UI', $fontSize, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $rect = New-Object System.Drawing.RectangleF 0, ([float]($s * 0.02)), $s, $s
    $kBrush = New-Object System.Drawing.SolidBrush $goldLight
    $g.DrawString('K', $font, $kBrush, $rect, $sf)

    # Corner accent line
    $accentPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(200, 212, 175, 55)), ([float]($s * 0.022))
    $g.DrawLine($accentPen, [float]($s * 0.70), [float]($s * 0.80), [float]($s * 0.80), [float]($s * 0.80))
    $g.Dispose()
    return $bmp
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = @()
foreach ($sz in $sizes) {
    $bmp = Render-Icon $sz
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += [pscustomobject]@{ Size = $sz; Bytes = $ms.ToArray(); Bitmap = $bmp }
    $ms.Dispose()
}

# Save 256 PNG
$pngPath = Join-Path $OutDirectory 'app.png'
$frames | Where-Object { $_.Size -eq 256 } | ForEach-Object { [IO.File]::WriteAllBytes($pngPath, $_.Bytes) }

# Assemble ICO (PNG-compressed frames)
$icoPath = Join-Path $OutDirectory 'app.ico'
$fs = [IO.File]::Create($icoPath)
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $dim = if ($f.Size -ge 256) { [byte]0 } else { [byte]$f.Size }
    $bw.Write($dim); $bw.Write($dim); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32)
    $bw.Write([uint32]$f.Bytes.Length); $bw.Write([uint32]$offset)
    $offset += $f.Bytes.Length
}
foreach ($f in $frames) { $bw.Write($f.Bytes) }
$bw.Flush(); $bw.Dispose(); $fs.Dispose()
foreach ($f in $frames) { $f.Bitmap.Dispose() }
Write-Host "Icon written: $icoPath ($((Get-Item $icoPath).Length) bytes), $pngPath"
