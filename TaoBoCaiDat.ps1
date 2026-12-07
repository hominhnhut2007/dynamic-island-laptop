# Đóng gói toàn bộ app thành MỘT file cài đặt: DynamicIsland-CaiDat.cmd
# Sang máy mới chỉ cần mở file đó (nhấp đúp). Chạy lại script này mỗi khi sửa app.
#   -CongKhai : bỏ thư mục fonts/ và themes/ (font thương mại, ảnh có bản quyền) để chia sẻ công khai
#   -Out      : đường dẫn file kết quả (mặc định DynamicIsland-CaiDat.cmd cạnh script)
param([switch]$CongKhai, [string]$Out)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$out = if ($Out) { $Out } else { Join-Path $dir 'DynamicIsland-CaiDat.cmd' }

# 1) Gom các file cần thiết vào thư mục tạm rồi nén zip
$stage = Join-Path $env:TEMP ('di-stage-' + [guid]::NewGuid())
New-Item -ItemType Directory -Force $stage | Out-Null
foreach ($f in 'DynamicIsland.cs', 'DynamicIsland.ps1', 'GoCaiDat.ps1', 'DynamicIsland.ico') { Copy-Item (Join-Path $dir $f) $stage }
if (-not $CongKhai) {
    # Font + ảnh theme chỉ đóng gói khi có sẵn (app vẫn chạy nếu thiếu: dùng Segoe UI và ẩn theme ảnh)
    foreach ($d in 'fonts', 'themes') { if (Test-Path (Join-Path $dir $d)) { Copy-Item (Join-Path $dir $d) (Join-Path $stage $d) -Recurse } }
}
$zip = "$stage.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, 'Optimal', $false)
$b64 = [Convert]::ToBase64String([IO.File]::ReadAllBytes($zip), 'InsertLineBreaks')
Remove-Item $stage -Recurse -Force; Remove-Item $zip -Force

# 2) Phần đầu file: lệnh cmd gọi PowerShell đọc lại chính file này và chạy đoạn cài đặt
$head = @'
@echo off
chcp 65001 >nul
title Dynamic Island - Cai dat
set "DI_SELF=%~f0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -Command "$s=[IO.File]::ReadAllText($env:DI_SELF,[Text.Encoding]::UTF8); $a=$s.IndexOf('#==P'+'S==#'); $b=$s.IndexOf('#==E'+'ND==#'); iex $s.Substring($a,$b-$a)"
exit /b
#==PS==#
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.IO.Compression.FileSystem
try {
    $test = $env:DI_TEST_DEST
    $dest = if ($test) { $test } else { Join-Path $env:LOCALAPPDATA 'Programs\DynamicIsland' }
    Write-Host ''
    Write-Host '  Dang cai Dynamic Island...' -ForegroundColor Cyan
    Write-Host "  Thu muc: $dest"

    if (-not $test) {
        Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
            Where-Object { $_.CommandLine -like '*DynamicIsland.ps1*' } |
            ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
        Start-Sleep -Milliseconds 500
    }

    # Giải nén dữ liệu nhúng ở cuối file
    $txt = [IO.File]::ReadAllText($env:DI_SELF, [Text.Encoding]::UTF8)
    $mark = '#==DA' + 'TA==#'
    $bytes = [Convert]::FromBase64String($txt.Substring($txt.IndexOf($mark) + $mark.Length).Trim())
    $zip = Join-Path $env:TEMP ('di-' + [guid]::NewGuid() + '.zip')
    [IO.File]::WriteAllBytes($zip, $bytes)
    New-Item -ItemType Directory -Force $dest | Out-Null
    $za = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        foreach ($e in $za.Entries) {
            if ($e.Name -eq '') { continue }
            $target = Join-Path $dest ($e.FullName -replace '/', '\')
            New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $target, $true)
        }
    } finally { $za.Dispose(); Remove-Item $zip -Force -ErrorAction SilentlyContinue }
    Get-ChildItem $dest -Recurse -File | Unblock-File

    if (-not $test) {
        # Shortcut ở Desktop + Start Menu (tìm "Dynamic Island" trong Start là thấy)
        $sh = New-Object -ComObject WScript.Shell
        $ps1 = Join-Path $dest 'DynamicIsland.ps1'
        $programs = [Environment]::GetFolderPath('Programs')
        foreach ($lnkPath in @((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Dynamic Island.lnk'), (Join-Path $programs 'Dynamic Island.lnk'))) {
            $l = $sh.CreateShortcut($lnkPath)
            $l.TargetPath = "$env:WINDIR\System32\conhost.exe"
            $l.Arguments = "--headless powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File `"$ps1`""
            $l.WorkingDirectory = $dest
            $l.IconLocation = Join-Path $dest 'DynamicIsland.ico'
            $l.Description = 'Dynamic Island cho laptop'
            $l.Save()
        }
        # WScript.Shell không lưu được tên có chữ "ỡ": tạo tên không dấu rồi đổi tên
        $tmpLnk = Join-Path $programs 'Go Dynamic Island.lnk'
        $u = $sh.CreateShortcut($tmpLnk)
        $u.TargetPath = "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
        $u.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$(Join-Path $dest 'GoCaiDat.ps1')`""
        $u.IconLocation = Join-Path $dest 'DynamicIsland.ico'
        $u.Save()
        Move-Item -LiteralPath $tmpLnk -Destination (Join-Path $programs 'Gỡ Dynamic Island.lnk') -Force

        # Mở app luôn
        Start-Process "$env:WINDIR\System32\conhost.exe" -ArgumentList "--headless powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File `"$ps1`"" -WorkingDirectory $dest
        [System.Windows.Forms.MessageBox]::Show(
            "Đã cài xong Dynamic Island!`n`n• Đảo sẽ hiện ở mép trên màn hình sau vài giây.`n• Mở lại bằng shortcut ""Dynamic Island"" trên Desktop hoặc tìm trong Start.`n• Gỡ cài đặt: tìm ""Gỡ Dynamic Island"" trong Start.",
            'Dynamic Island') | Out-Null
    }
    Write-Host '  Xong!' -ForegroundColor Green
}
catch {
    [System.Windows.Forms.MessageBox]::Show("Cài đặt không thành công:`n`n$($_.Exception.Message)", 'Dynamic Island') | Out-Null
    exit 1
}
#==END==#
#==DATA==#
'@

# 3) Ghi file: UTF-8 KHÔNG có BOM (BOM làm hỏng dòng đầu của file .cmd), xuống dòng kiểu Windows
$content = ($head -replace "`r?`n", "`r`n") + "`r`n" + ($b64 -replace "`r?`n", "`r`n") + "`r`n"
[IO.File]::WriteAllText($out, $content, (New-Object Text.UTF8Encoding $false))
"Đã tạo: $out  ($([Math]::Round((Get-Item $out).Length / 1MB, 2)) MB)"
