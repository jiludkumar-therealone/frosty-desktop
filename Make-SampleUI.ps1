# Synthetic desktop for exercising small radii, low contrast and nested panels.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$bitmap = [Drawing.Bitmap]::new(1920,1080)
$g = [Drawing.Graphics]::FromImage($bitmap)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'AntiAliasGridFit'
function ColorOf($hex) { [Drawing.ColorTranslator]::FromHtml("#$hex") }
function Box($x,$y,$w,$h,$r,$hex) {
    $b = [Drawing.SolidBrush]::new((ColorOf $hex))
    $p = [Drawing.Drawing2D.GraphicsPath]::new()
    try {
        if (!$r) { $g.FillRectangle($b,$x,$y,$w,$h); return }
        $d=2*$r
        $p.AddArc($x,$y,$d,$d,180,90)
        $p.AddArc(($x+$w-$d),$y,$d,$d,270,90)
        $p.AddArc(($x+$w-$d),($y+$h-$d),$d,$d,0,90)
        $p.AddArc($x,($y+$h-$d),$d,$d,90,90)
        $p.CloseFigure()
        $g.FillPath($b,$p)
    } finally { $p.Dispose(); $b.Dispose() }
}
function Label($x,$y,$size,$value,$hex='f5f7ff',$style='Regular') {
    $font = [Drawing.Font]::new('Segoe UI',$size,$style,'Pixel')
    $brush = [Drawing.SolidBrush]::new((ColorOf $hex))
    try { $g.DrawString($value,$font,$brush,[single]$x,[single]$y) }
    finally { $font.Dispose(); $brush.Dispose() }
}
try {
    $bg = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0,0,1920,1080),(ColorOf '202948'),(ColorOf 'c17568'),38)
    $g.FillRectangle($bg,0,0,1920,1080)
    $bg.Dispose()
    Box 1580 102 148 148 74 'ffca99'
    foreach ($i in 0..2) {
        $b=[Drawing.SolidBrush]::new((ColorOf @('734b64','503c59','342e4c')[$i]))
        $y=410+155*$i
        $p=[Drawing.Drawing2D.GraphicsPath]::new()
        $p.AddBezier(0,($y+120),600,($y-400),1050,($y+560),1920,($y-100))
        $p.AddLine(1920,1080,0,1080)
        $p.CloseFigure()
        $g.FillPath($b,$p)
        $p.Dispose(); $b.Dispose()
    }
    $names='Archive','Photos','Notes','Projects','Shared','Reports'
    foreach ($i in 0..5) {
        $y=56+$i*132
        $accent=@('ffc079','7ce3cd','c4baff')[$i%3]
        Box 54 $y 22 15 5 $accent
        Box 54 ($y+6) 46 31 6 $accent
        Box 61 ($y+14) 32 4 2 'fff3db'
        Label (75-$names[$i].Length*4) ($y+42) 16 $names[$i]
    }
    Box 361 165 1198 736 26 '292439'
    Box 361 157 1198 736 26 '1a2131'
    Box 361 157 1198 62 26 '394456'
    Box 361 190 1198 29 0 '394456'
    Box 390 178 20 20 6 '80e5ce'
    Label 420 174 19 'Workspace    /    Overview'
    Label 1420 168 24 '_       +      x'
    foreach ($i in 0..3) {
        $x=400+155*$i
        Box $x 249 137 47 15 @('86e5ce','38465e','38465e','38465e')[$i]
        Label ($x+31) 260 18 @('+  New','   Open','  Share',' Export')[$i] @('152835','ffffff','ffffff','ffffff')[$i]
    }
    Box 1175 249 335 47 23 '303b50'
    Label 1202 260 18 'Search folders' 'c5cddf'
    Box 400 337 676 505 20 '273247'
    Label 445 373 29 'Recent files' 'ffffff' 'Bold'
    Label 447 424 17 'NAME' 'abb9cf'
    Label 860 424 17 'MODIFIED' 'abb9cf'
    foreach ($i in 0..4) {
        $y=464+$i*70
        Box 442 $y 590 1 0 '435169'
        Box 448 ($y+22) 29 29 8 @('8ee6cb','f7b779','a4bcfd')[$i%3]
        Label 495 ($y+20) 20 @('Design library','Spring collection','Project brief','Field notes','Resources')[$i]
        Label 862 ($y+21) 18 @('Today','Yesterday','Mon, 12:40','Fri, 10:25','Wed, 09:32')[$i] 'b9c9de'
    }
    Box 1106 337 404 505 20 'e1e6ed'
    Label 1143 374 27 'Storage' '202c42' 'Bold'
    Label 1143 430 20 '62 GB of 100 GB used' '40516b'
    Box 1148 488 311 14 7 'b6c0d1'
    Box 1148 488 194 14 7 '246f79'
    Label 1143 554 19 'Files and documents' '40516b'
    Label 1143 600 19 'Photos and media' '40516b'
    Box 1146 744 211 52 26 '293852'
    Label 1184 756 19 'Manage files'
    Box 0 1014 1920 66 0 '111927'
    Box 25 1025 113 44 13 '3b506d'
    Label 56 1034 18 'Start'
    foreach ($i in 0..3) { Box (172+$i*55) 1032 31 31 9 @('fab578','89d8cc','aabffc','c9afff')[$i] }
    Label 1800 1035 17 '09:42 AM'
    $bitmap.Save((Join-Path $PSScriptRoot 'Sample-ui.png'),[Drawing.Imaging.ImageFormat]::Png)
} finally { $g.Dispose(); $bitmap.Dispose() }
