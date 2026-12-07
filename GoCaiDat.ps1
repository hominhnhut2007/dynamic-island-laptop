# Gỡ Dynamic Island khỏi máy (mở từ Start Menu: "Gỡ Dynamic Island")
Add-Type -AssemblyName System.Windows.Forms
$ans = [System.Windows.Forms.MessageBox]::Show(
    "Gỡ Dynamic Island khỏi máy này?`n`nApp, shortcut và cài đặt của bạn sẽ bị xóa.",
    'Dynamic Island', 'YesNo', 'Question')
if ($ans -ne 'Yes') { return }

$dir = Split-Path -Parent $MyInvocation.MyCommand.Path

# Tắt app đang chạy
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object { $_.CommandLine -like '*DynamicIsland.ps1*' } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }

# Shortcut, khởi động cùng Windows, cài đặt, ảnh nền đã nhập
$programs = [Environment]::GetFolderPath('Programs')
Remove-Item (Join-Path ([Environment]::GetFolderPath('Desktop')) 'Dynamic Island.lnk') -ErrorAction SilentlyContinue
Remove-Item (Join-Path $programs 'Dynamic Island.lnk') -ErrorAction SilentlyContinue
Remove-Item (Join-Path $programs 'Gỡ Dynamic Island.lnk') -ErrorAction SilentlyContinue
Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'DynamicIslandLaptop' -ErrorAction SilentlyContinue
Remove-Item 'HKCU:\Software\DynamicIslandLaptop' -Recurse -ErrorAction SilentlyContinue
Remove-Item (Join-Path $env:APPDATA 'DynamicIslandLaptop') -Recurse -Force -ErrorAction SilentlyContinue

# Xóa thư mục app sau khi script này thoát
Start-Process cmd.exe -ArgumentList "/c timeout /t 2 /nobreak >nul & rmdir /s /q `"$dir`"" -WindowStyle Hidden
[System.Windows.Forms.MessageBox]::Show('Đã gỡ Dynamic Island.', 'Dynamic Island') | Out-Null
