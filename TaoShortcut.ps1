# Tạo icon + shortcut "Dynamic Island" trong thư mục này (và trên Desktop nếu chạy với -Desktop)
param([switch]$Desktop)
Add-Type -AssemblyName System.Drawing
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$ico = Join-Path $dir 'DynamicIsland.ico'

# Vẽ icon: viên thuốc đen có chấm xanh
$bmp = New-Object System.Drawing.Bitmap 64, 64
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
$path.AddArc(2, 18, 28, 28, 90, 180); $path.AddArc(34, 18, 28, 28, 270, 180); $path.CloseFigure()
$g.FillPath([System.Drawing.Brushes]::Black, $path)
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(210, 255, 255, 255)), 2.5
$g.DrawPath($pen, $path)
$g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(48, 209, 88))), 42, 26, 12, 12)
$h = $bmp.GetHicon()
$icon = [System.Drawing.Icon]::FromHandle($h)
$fs = [System.IO.File]::Create($ico); $icon.Save($fs); $fs.Close()

$targets = @(Join-Path $dir 'Dynamic Island.lnk')
if ($Desktop) { $targets += Join-Path ([Environment]::GetFolderPath('Desktop')) 'Dynamic Island.lnk' }
$sh = New-Object -ComObject WScript.Shell
foreach ($t in $targets) {
    $l = $sh.CreateShortcut($t)
    $l.TargetPath = "$env:WINDIR\System32\conhost.exe"
    $l.Arguments = "--headless powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File `"$(Join-Path $dir 'DynamicIsland.ps1')`""
    $l.WorkingDirectory = $dir
    $l.IconLocation = $ico
    $l.Description = 'Dynamic Island cho laptop'
    $l.Save()
    "Đã tạo: $t"
}
