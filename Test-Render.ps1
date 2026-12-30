# All runs use local synthetic input, including the optional time lapse.
param([switch]$Video)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$folder = Join-Path $PSScriptRoot 'Preview'
[void][IO.Directory]::CreateDirectory($folder)

function Invoke-FrostRender([string]$Options, [string]$Source = 'Sample.png', [int]$Timeout = 60000) {
    $info = New-Object Diagnostics.ProcessStartInfo
    $info.FileName = Join-Path $PSScriptRoot 'FrostyDesktop.scr'
    $info.WorkingDirectory = $PSScriptRoot
    $info.UseShellExecute = $false
    $info.RedirectStandardError = $true
    $info.Arguments = "--image $Source --seed 28 --duration 68 --density 100 --sparkle $Options"
    $proc = [Diagnostics.Process]::Start($info)
    try {
        if (!$proc.WaitForExit($Timeout)) {
            $proc.Kill()
            throw 'Timeout rendering sample.'
        }
        if ($proc.ExitCode -ne 0) { throw $proc.StandardError.ReadToEnd() }
    } finally { $proc.Dispose() }
}
function Get-FrameHash($Name) {
    (Get-FileHash -LiteralPath (Join-Path $folder "$Name.png")).Hash
}

# Sample the thin rims at pixel resolution. Use a larger stride for broad regions.
function Measure-Change($Image, [int]$X, [int]$Y, [int]$Width, [int]$Height, [int]$Step=1) {
    $sum = 0.0
    $n = 0
    for ($row=$Y; $row -lt ($Y+$Height); $row+=$Step) {
        for ($col=$X; $col -lt ($X+$Width); $col+=$Step) {
            $a=$source.GetPixel($col,$row)
            $b=$Image.GetPixel($col,$row)
            $sum += [Math]::Abs([int]$a.R-$b.R) + [Math]::Abs([int]$a.G-$b.G) + [Math]::Abs([int]$a.B-$b.B)
            $n++
        }
    }
    $sum / (3*$n)
}

Invoke-FrostRender ('--screenshot-at 0 Preview\v3-sample-start.png --screenshot-at 5 Preview\v3-sample-05s.png ' +
    '--screenshot-at 20 Preview\v3-sample-20s.png --screenshot-at 45 Preview\v3-sample-45s.png ' +
    '--screenshot-at 68 Preview\v3-sample-frozen.png --benchmark Preview\v3-benchmark.txt')
$mid=Get-FrameHash 'v3-sample-20s'
Invoke-FrostRender '--screenshot-at 20 Preview\v3-sample-repeat.png'
if ($mid -ne (Get-FrameHash 'v3-sample-repeat')) { throw 'Non-deterministic render.' }
foreach ($option in '--duration 90','--density 50','--no-sparkle','--seed 17') {
    Invoke-FrostRender "--screenshot-at 20 Preview\v3-sample-variant.png $option"
    if ($mid -eq (Get-FrameHash 'v3-sample-variant')) { throw "No effect from $option" }
}
Invoke-FrostRender '--no-sparkle --screenshot-at 68 Preview\v3-sample-repeat.png --screenshot-at 100 Preview\v3-sample-variant.png'
if ((Get-FrameHash 'v3-sample-repeat') -ne (Get-FrameHash 'v3-sample-variant')) { throw 'Growth exceeded duration.' }

$source=[Drawing.Bitmap]::new((Join-Path $PSScriptRoot 'Sample.png'))
$start=[Drawing.Bitmap]::new((Join-Path $folder 'v3-sample-start.png'))
$early=[Drawing.Bitmap]::new((Join-Path $folder 'v3-sample-05s.png'))
$rims=[Drawing.Bitmap]::new((Join-Path $folder 'v3-sample-20s.png'))
$film=[Drawing.Bitmap]::new((Join-Path $folder 'v3-sample-45s.png'))
$frozen=[Drawing.Bitmap]::new((Join-Path $folder 'v3-sample-frozen.png'))
try {
    if ((Measure-Change $start 0 0 1920 1080 6) -gt 0.1) { throw 'Initial frame differs from input.' }
    $corner=Measure-Change $early 390 180 20 20
    $line=Measure-Change $early 730 186 500 8
    $title=Measure-Change $rims 730 186 500 8
    $bar=Measure-Change $rims 580 1024 800 8
    $icon=Measure-Change $rims 47 42 36 31
    $blank=Measure-Change $rims 730 100 500 40 3
    $dates=Measure-Change $rims 945 365 175 390 3
    $near=Measure-Change $film 1490 400 65 280 3
    $center=Measure-Change $film 700 400 160 280 3
    $end=Measure-Change $frozen 700 400 160 280 3
    $wall=Measure-Change $frozen 730 100 500 40 3
    $contrast=[int]$frozen.GetPixel(780,540).R-$frozen.GetPixel(300,540).R
    Write-Host ('RGB delta at 5s corner {0:F1}, straight {1:F1}. At 20s title {2:F1}, taskbar {3:F1}, icon {4:F1}, text {5:F1}, blank {6:F1}.' -f $corner,$line,$title,$bar,$icon,$dates,$blank)
    Write-Host ('At 45s inner margin {0:F1}, center {1:F1}. Frozen center {2:F1}, wallpaper {3:F1}, panel contrast {4}.' -f $near,$center,$end,$wall,$contrast)
    if ($corner -lt $line+3 -or $title -lt $line+10) { throw 'Check corner-first growth.' }
    if ($title -lt $blank+12 -or $bar -lt $blank+12 -or $icon -lt $blank+6 -or $dates -gt 12) { throw 'Check UI rims or early readability.' }
    if ($near -lt $center+2 -or $end -lt $center+5 -or $wall -lt 15 -or $contrast -lt 45) { throw 'Check panel fill, coverage or visibility.' }
} finally {
    $source.Dispose()
    $start.Dispose()
    $early.Dispose()
    $rims.Dispose()
    $film.Dispose()
    $frozen.Dispose()
}
foreach ($name in 'v3-sample-start.png','v3-sample-repeat.png','v3-sample-variant.png') {
    Remove-Item -LiteralPath (Join-Path $folder $name)
}
Invoke-FrostRender ('--screenshot-at 5 Preview\v3-ui-05s.png --screenshot-at 20 Preview\v3-ui-20s.png ' +
    '--screenshot-at 45 Preview\v3-ui-45s.png --screenshot-at 68 Preview\v3-ui-frozen.png ' +
    '--benchmark Preview\v3-ui-benchmark.txt') 'Sample-ui.png'
$source=[Drawing.Bitmap]::new((Join-Path $PSScriptRoot 'Sample-ui.png'))
$early=[Drawing.Bitmap]::new((Join-Path $folder 'v3-ui-05s.png'))
$rims=[Drawing.Bitmap]::new((Join-Path $folder 'v3-ui-20s.png'))
$film=[Drawing.Bitmap]::new((Join-Path $folder 'v3-ui-45s.png'))
try {
    # The left curve and top of "Manage files" should frost before its label.
    $curve=Measure-Change $rims 1143 753 11 34
    $edge=Measure-Change $rims 1180 741 140 7
    $label=Measure-Change $rims 1185 757 120 24
    $shoulder=Measure-Change $early 393 332 25 25
    $straight=Measure-Change $early 530 333 390 8
    $text=Measure-Change $film 1145 554 197 73 2
    Write-Host ('UI at 5s rounded corner {0:F1}, straight {1:F1}. At 20s button curve {2:F1}, top {3:F1}, label {4:F1}. At 45s storage text {5:F1}.' -f $shoulder,$straight,$curve,$edge,$label,$text)
    if ($shoulder -lt $straight+3 -or $curve -lt $label+8 -or $edge -lt $label+8 -or $label -gt 10 -or $text -gt 14) {
        throw 'Check rounded corners, button edges or panel readability.'
    }
    $crop=$film.Clone([Drawing.Rectangle]::new(968,64,800,484),$film.PixelFormat)
    try { $crop.Save((Join-Path $folder 'v3-closeup.png'),[Drawing.Imaging.ImageFormat]::Png) }
    finally { $crop.Dispose() }
} finally {
    $source.Dispose()
    $early.Dispose()
    $rims.Dispose()
    $film.Dispose()
}
Get-Content -LiteralPath (Join-Path $folder 'v3-benchmark.txt')
Get-Content -LiteralPath (Join-Path $folder 'v3-ui-benchmark.txt')
Write-Host 'Render tests passed.'

if ($Video) {
    $ffmpeg = (Get-Command ffmpeg.exe -ErrorAction SilentlyContinue).Source
    if (!$ffmpeg) {
        $ffmpeg = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\Gyan.FFmpeg*\*\bin\ffmpeg.exe" |
            Select-Object -First 1 -ExpandProperty FullName
    }
    if (!$ffmpeg) { throw 'Could not find ffmpeg.exe for -Video.' }
    $name = 'frames-' + [Guid]::NewGuid().ToString('N')
    $frames = Join-Path $folder $name
    [void][IO.Directory]::CreateDirectory($frames)
    try {
        $shots = foreach ($i in 0..272) {
            $seconds=($i/4.0).ToString([Globalization.CultureInfo]::InvariantCulture)
            '--screenshot-at {0} Preview\{1}\{2:D3}.png' -f $seconds,$name,$i
        }
        Write-Host 'Rendering 273 frames from Sample-ui.png...'
        Invoke-FrostRender ($shots -join ' ') 'Sample-ui.png' 300000
        & $ffmpeg -hide_banner -loglevel error -y -framerate 24 -i "$frames\%03d.png" -vf 'scale=1280:-2:flags=lanczos,tpad=stop_mode=clone:stop_duration=1' -c:v libx264 -crf 16 -pix_fmt yuv420p -movflags +faststart "$folder\v3-growth.mp4"
        if ($LASTEXITCODE) { throw 'Video encoding failed.' }
        Write-Host 'Encoded Preview\v3-growth.mp4 at 6x speed.'
    } finally {
        foreach ($i in 0..272) {
            $path=Join-Path $frames ('{0:D3}.png' -f $i)
            if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
        }
        [IO.Directory]::Delete($frames)
    }
}
