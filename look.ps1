$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -property installationPath
$bin = "$env:USERPROFILE\.local\bin"; New-Item -ItemType Directory -Force $bin | Out-Null
& "$vs\MSBuild\Current\Bin\Roslyn\csc.exe" -nologo "-out:$bin\claude.exe" tests\Fake.cs
"61" | Set-Content "$bin\mode.txt"
$cfg = "$env:APPDATA\ClaudeMeter"
"92" | Set-Content "$bin\mode.txt"; "96" | Set-Content "$bin\session.txt"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public class U{[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();[DllImport("user32.dll")]public static extern bool SetCursorPos(int x,int y);[DllImport("user32.dll")]public static extern void mouse_event(int f,int x,int y,int d,IntPtr e);[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindow(string c,string n);[StructLayout(LayoutKind.Sequential)]public struct R{public int L,T,Ri,B;}[DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);[DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);}'
[U]::SetProcessDPIAware() | Out-Null
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$script:n = 0
$sheet = New-Object System.Drawing.Bitmap 1500, 2100
$g = [System.Drawing.Graphics]::FromImage($sheet)
function Shot($name) { $x = ($script:n % 2) * 750; $y = [Math]::Floor($script:n / 2) * 525; $g.CopyFromScreen($b.Right - 745, $b.Bottom - 520, $x, $y, (New-Object System.Drawing.Size 745, 520)); $script:n++ }
function Win { $r = New-Object U+R; $h = [U]::FindWindow([NullString]::Value, "Claude Meter"); [U]::GetWindowRect($h, [ref]$r) | Out-Null; Write-Host "window $($r.L),$($r.T) $($r.Ri),$($r.B) visible $([U]::IsWindowVisible($h))"; $r }
function To($x, $y) { [U]::SetCursorPos($x, $y) | Out-Null; [U]::mouse_event(1, 1, 0, 0, 0); Start-Sleep -Milliseconds 150 }
function Click { [U]::mouse_event(2, 0, 0, 0, 0); Start-Sleep -Milliseconds 60; [U]::mouse_event(4, 0, 0, 0, 0) }
function Right { [U]::mouse_event(8, 0, 0, 0, 0); Start-Sleep -Milliseconds 60; [U]::mouse_event(16, 0, 0, 0, 0) }
Write-Host "screen $b"
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1
Get-Process SystemPropertiesPerformance, SystemSettingsAdminFlows -ErrorAction SilentlyContinue | Stop-Process
$app = "$env:LOCALAPPDATA\Programs\Claude Meter\ClaudeMeter.exe"
function Fresh($setup) {
  Get-Process ClaudeMeter -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1
  Remove-Item -Recurse -Force $cfg -ErrorAction SilentlyContinue
  Start-Process $setup "/VERYSILENT /SUPPRESSMSGBOXES" -Wait
  Write-Host "ok: installed $((Get-Item $app).VersionInfo.FileVersion), settings there $(Test-Path $cfg)"
  Start-Process $app
}
Fresh "$pwd\out\ClaudeMeterSetup.exe"; Start-Sleep 7; Shot fresh
To ($b.Right - 120) ($b.Bottom - 48 - 50); Click; Start-Sleep 1; Shot clicked
Get-Process ClaudeMeter | Stop-Process -Force; Start-Sleep 1
Write-Host "ok: settings $(Get-Content "$cfg\settings.json")"
'{"Theme":"Hidden Leaf"}' | Set-Content "$cfg\settings.json"
Start-Process $app; Start-Sleep 7; Shot leaf; Start-Sleep 3; Shot leaf2
To ($b.Right - 120) ($b.Bottom - 48 - 50); Click; Start-Sleep 1
$r = Win; $x = $r.Ri - 300; $y = [int](($r.T + $r.B) / 2) - 4
To $x $y; [U]::mouse_event(2, 0, 0, 0, 0); To $x ($y + 20); To ($x + 10) ($b.Bottom - 20); Start-Sleep 1; Shot over; [U]::mouse_event(4, 0, 0, 0, 0); Start-Sleep 1; To 300 200; Start-Sleep 1; Win | Out-Null; Shot plate
$docs = [Environment]::GetFolderPath("MyDocuments"); New-Item -ItemType Directory -Force "$docs\Claude Projects" | Out-Null
[IO.File]::WriteAllText("$docs\Claude Projects\Claude Meter.md", "- [x] a`n- [x] b`n- [ ] c`n"); Start-Sleep 24; Shot project
Write-Host "ok: list $(Get-Content "$cfg\Projects\Claude Meter.md")"
Write-Host "alive $(@(Get-Process ClaudeMeter).Count) cpu $((Get-Process ClaudeMeter).CPU)"
$enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | ? MimeType -eq "image/jpeg"
$ep = New-Object System.Drawing.Imaging.EncoderParameters 1; $ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]85)
$m = New-Object System.IO.MemoryStream; $sheet.Save($m, $enc, $ep); $t = [Convert]::ToBase64String($m.ToArray())
for ($j = 0; $j -lt $t.Length; $j += 4000) { "PIC " + $t.Substring($j, [Math]::Min(4000, $t.Length - $j)) }
