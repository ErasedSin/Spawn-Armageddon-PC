# Draws the launcher and game icon (green S on black, red slash) into a
# multi-size .ico with PNG images inside.
param([string]$Out = "$PSScriptRoot\spawn.ico")
Add-Type -AssemblyName System.Drawing
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = @()
foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = "AntiAlias"
    $g.TextRenderingHint = "AntiAliasGridFit"
    $g.Clear([System.Drawing.Color]::Transparent)
    $r = New-Object System.Drawing.Rectangle 0, 0, ($s - 1), ($s - 1)
    $bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush $r, ([System.Drawing.Color]::FromArgb(255, 12, 30, 16)), ([System.Drawing.Color]::FromArgb(255, 4, 6, 5)), 90
    $rad = [Math]::Max(2, [int]($s / 6))
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $rad * 2
    $path.AddArc(0, 0, $d, $d, 180, 90); $path.AddArc($s - 1 - $d, 0, $d, $d, 270, 90)
    $path.AddArc($s - 1 - $d, $s - 1 - $d, $d, $d, 0, 90); $path.AddArc(0, $s - 1 - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $g.FillPath($bg, $path)
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 220, 40, 44)), ([Math]::Max(1, $s / 14))
    $g.DrawLine($pen, ($s * 0.18), ($s * 0.86), ($s * 0.86), ($s * 0.14))
    $font = New-Object System.Drawing.Font "Segoe UI Black", ($s * 0.62), ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
    $fmt = New-Object System.Drawing.StringFormat
    $fmt.Alignment = "Center"; $fmt.LineAlignment = "Center"
    $rf = New-Object System.Drawing.RectangleF 0, ($s * 0.02), $s, $s
    $glow = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(120, 40, 220, 100))
    $rg = New-Object System.Drawing.RectangleF (-$s * 0.03), 0, $s, $s
    $g.DrawString("S", $font, $glow, $rg, $fmt)
    $g.DrawString("S", $font, (New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 76, 232, 112))), $rf, $fmt)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += , $ms.ToArray()
    $bmp.Dispose()
}
$fs = [System.IO.File]::Create($Out)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $b = if ($s -ge 256) { 0 } else { $s }
    $w.Write([byte]$b); $w.Write([byte]$b); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Close()
"icon: $Out"
