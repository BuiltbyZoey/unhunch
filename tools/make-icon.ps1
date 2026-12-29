# Draws the app icon (a figure sitting up straight, with its hunched shadow behind) and saves Unhunch.ico.
# Run it only if you want to change the icon.
Add-Type -AssemblyName System.Drawing
$out = Join-Path $PSScriptRoot '..\src\Unhunch.App\Unhunch.ico'
$sizes = 16, 20, 24, 32, 48, 64, 128, 256
$images = foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.ScaleTransform($s / 64, $s / 64)
    $tile = New-Object System.Drawing.Drawing2D.GraphicsPath
    $r = 28
    $tile.AddArc(0, 0, $r, $r, 180, 90); $tile.AddArc(64 - $r, 0, $r, $r, 270, 90)
    $tile.AddArc(64 - $r, 64 - $r, $r, $r, 0, 90); $tile.AddArc(0, 64 - $r, $r, $r, 90, 90); $tile.CloseFigure()
    # The same gradient as Plainly's icon and summary card
    $from = [System.Drawing.ColorTranslator]::FromHtml('#0A1A3F'); $to = [System.Drawing.ColorTranslator]::FromHtml('#1E6BFF')
    $blue = [System.Drawing.Drawing2D.LinearGradientBrush]::new([System.Drawing.PointF]::new(0, 0), [System.Drawing.PointF]::new(64, 64), $from, $to)
    $g.FillPath($blue, $tile)
    $large = $s -ge 24
    if ($large) {
        $ghost = [System.Drawing.Color]::FromArgb(95, 255, 255, 255)
        $pen = [System.Drawing.Pen]::new($ghost, 6); $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
        $g.DrawBezier($pen, 24, 51, 23, 40, 27, 31, 38, 28)
        $g.FillEllipse([System.Drawing.SolidBrush]::new($ghost), 41, 21, 13, 13)
    }
    $width = if ($large) { 7 } else { 9 }
    $x = if ($large) { 24 } else { 32 }
    $white = [System.Drawing.Pen]::new([System.Drawing.Color]::White, $width); $white.StartCap = 'Round'; $white.EndCap = 'Round'
    $g.DrawLine($white, $x, 51, $x, 31)
    $g.FillEllipse([System.Drawing.Brushes]::White, [single]($x - 8.5), [single]9, [single]17, [single]17)
    $g.Dispose()
    $m = New-Object System.IO.MemoryStream; $bmp.Save($m, 'Png'); , $m.ToArray()
}
$w = New-Object System.IO.BinaryWriter ([System.IO.File]::Create($out))
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = [byte]($sizes[$i] % 256)
    $w.Write($d); $w.Write($d); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset); $offset += $images[$i].Length
}
foreach ($i in $images) { $w.Write([byte[]]$i) }
$w.Close()
