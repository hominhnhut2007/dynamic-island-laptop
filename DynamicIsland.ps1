# Trình khởi chạy Dynamic Island: biên dịch DynamicIsland.cs trong bộ nhớ rồi chạy.
# Mở bằng shortcut "Dynamic Island" (không hiện cửa sổ đen).
param([Parameter(ValueFromRemainingArguments = $true)] [string[]] $AppArgs)

$ErrorActionPreference = 'Stop'
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
try {
    $src = [System.IO.File]::ReadAllText((Join-Path $dir 'DynamicIsland.cs'), [System.Text.Encoding]::UTF8)
    Add-Type -TypeDefinition $src -Language CSharp -IgnoreWarnings -ReferencedAssemblies @(
        'PresentationFramework', 'PresentationCore', 'WindowsBase', 'System.Xaml',
        'System.Windows.Forms', 'System.Drawing'
    )
    [DynamicIsland.Program]::AppDir = $dir
    [DynamicIsland.Program]::LaunchCommand =
        "conhost.exe --headless powershell.exe -NoProfile -ExecutionPolicy Bypass -STA -File `"$($MyInvocation.MyCommand.Path)`""
    if ($null -eq $AppArgs) { $AppArgs = @() }
    [DynamicIsland.Program]::Main([string[]]$AppArgs)
}
catch {
    Add-Type -AssemblyName System.Windows.Forms
    [System.Windows.Forms.MessageBox]::Show("Không mở được Dynamic Island:`n`n$($_.Exception.Message)", 'Dynamic Island') | Out-Null
}
