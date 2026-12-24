# make-placeholder-ico.ps1 —— 生成“待替换”占位图标（灰色圆角方块 + 图片占位符号），不涉及任何设计内容
# 用法: pwsh -File make-placeholder-ico.ps1 -OutDir "D:\xxx\Assets"
param(
    [Parameter(Mandatory = $true)][string]$OutDir
)

Add-Type -AssemblyName System.Drawing

$size = 1024
$bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear([System.Drawing.Color]::Transparent)

function New-RoundRect([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

# 底板
$plate = New-RoundRect 32 32 960 960 210
$brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 232, 235, 240))
$g.FillPath($brush, $plate)
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 186, 193, 204)), 18
$g.DrawPath($pen, $plate)

# 占位图形：圆 + 两座山（通用“图片待替换”符号）
$fg = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 138, 147, 163))
$g.FillEllipse($fg, 300, 300, 130, 130)
$mount1 = New-Object System.Drawing.Drawing2D.GraphicsPath
$mount1.AddPolygon([System.Drawing.Point[]]@(
    [System.Drawing.Point]::new(250, 740),
    [System.Drawing.Point]::new(470, 470),
    [System.Drawing.Point]::new(690, 740)
))
$g.FillPath($fg, $mount1)
$mount2 = New-Object System.Drawing.Drawing2D.GraphicsPath
$mount2.AddPolygon([System.Drawing.Point[]]@(
    [System.Drawing.Point]::new(560, 740),
    [System.Drawing.Point]::new(700, 560),
    [System.Drawing.Point]::new(840, 740)
))
$g.FillPath($fg, $mount2)
$g.FillRectangle($fg, 250, 740, 590, 26)

$g.Dispose()
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$png = Join-Path $OutDir 'app.png'
$bmp.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()

& (Join-Path $PSScriptRoot 'png2ico.ps1') -PngPath $png -IcoPath (Join-Path $OutDir 'app.ico')
