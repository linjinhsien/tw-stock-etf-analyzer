<#
.SYNOPSIS
  REQ-SEC-1 smoke check: starts the desktop app, lists its process tree (including WebView2),
  reports any TCP/UDP listeners it owns, saves a half-size screenshot, then closes the app.
.EXAMPLE
  .\tools\smoke-no-listen.ps1 -Exe .\src\TwStock.App\bin\Debug\net8.0-windows\TwStock.App.exe -Shot $env:TEMP\shot.png
#>
param([string]$Exe, [string]$Shot)
$env:DOTNET_ROOT = "$env:USERPROFILE\.dotnet"
$p = Start-Process $Exe -PassThru
Start-Sleep 12
$p.Refresh()
Write-Output ("running: " + (-not $p.HasExited) + "  title: " + $p.MainWindowTitle)

$all = @($p.Id)
for ($i = 0; $i -lt 3; $i++) {
    $all = @(@($all) + @(Get-CimInstance Win32_Process | Where-Object { $all -contains $_.ParentProcessId } | ForEach-Object { [int]$_.ProcessId }) | Sort-Object -Unique)
}
$wv = Get-CimInstance Win32_Process -Filter "Name = 'msedgewebview2.exe'" | Where-Object { $_.CommandLine -match 'TwStock\.App' } | ForEach-Object { [int]$_.ProcessId }
$all = @(@($all) + @($wv) | Sort-Object -Unique)
Write-Output ("processes: " + ((Get-Process -Id $all -ErrorAction SilentlyContinue | ForEach-Object { "$($_.ProcessName)($($_.Id))" }) -join ', '))

$listen = Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | Where-Object { $all -contains $_.OwningProcess }
Write-Output ("TCP listening ports owned by app tree: " + $(if ($listen) { ($listen | ForEach-Object { "$($_.LocalAddress):$($_.LocalPort)" }) -join ', ' } else { 'none' }))
$udp = Get-NetUDPEndpoint -ErrorAction SilentlyContinue | Where-Object { $all -contains $_.OwningProcess }
Write-Output ("UDP endpoints owned by app tree: " + $(if ($udp) { ($udp | ForEach-Object { "$($_.LocalAddress):$($_.LocalPort)" }) -join ', ' } else { 'none' }))

try {
Add-Type -AssemblyName System.Drawing
if (-not ('TwStockWin' -as [type])) { Add-Type @'
using System; using System.Runtime.InteropServices;
public static class TwStockWin { [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd); public struct R { public int L, T, Rt, B; } }
'@ }
[TwStockWin]::ShowWindow($p.MainWindowHandle, 9) | Out-Null  # SW_RESTORE
[TwStockWin]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
Start-Sleep 3
$r = New-Object TwStockWin+R
[TwStockWin]::GetWindowRect($p.MainWindowHandle, [ref]$r) | Out-Null
$bmp = New-Object System.Drawing.Bitmap ($r.Rt - $r.L), ($r.B - $r.T)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
$small = New-Object System.Drawing.Bitmap $bmp, ([int]($bmp.Width / 2)), ([int]($bmp.Height / 2))
$small.Save($Shot)
$g.Dispose(); $bmp.Dispose(); $small.Dispose()
Write-Output "screenshot: $Shot"
}
catch {
    Write-Output ("screenshot failed: " + $_.Exception.Message)
}
finally {

$p.CloseMainWindow() | Out-Null
Start-Sleep 3
if (-not $p.HasExited) { $p.Kill() }
Write-Output ("exited: " + $p.HasExited + " code: " + $p.ExitCode)
}
