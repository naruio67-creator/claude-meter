$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -property installationPath
$bin = "$env:USERPROFILE\.local\bin"; New-Item -ItemType Directory -Force $bin | Out-Null
& "$vs\MSBuild\Current\Bin\Roslyn\csc.exe" -nologo "-out:$bin\claude.exe" tests\Fake.cs
"61" | Set-Content "$bin\mode.txt"
$cfg = "$env:APPDATA\ClaudeMeter"; New-Item -ItemType Directory -Force $cfg | Out-Null
'{"InTray":true,"Theme":"Astra Militarum","SwitchThemes":true,"SwitchHours":5,"ThemeSince":1}' | Set-Content "$cfg\settings.json"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type 'using System;using System.Runtime.InteropServices;public class U{[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();[DllImport("user32.dll")]public static extern bool SetCursorPos(int x,int y);[DllImport("user32.dll")]public static extern void mouse_event(int f,int x,int y,int d,IntPtr e);[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindow(string c,string n);[StructLayout(LayoutKind.Sequential)]public struct R{public int L,T,Ri,B;}[DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);[DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);}'
[U]::SetProcessDPIAware() | Out-Null
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$script:n = 0
$sheet = New-Object System.Drawing.Bitmap 1500, 2700
$g = [System.Drawing.Graphics]::FromImage($sheet)
function Shot($name) { $x = ($script:n % 2) * 750; $y = [Math]::Floor($script:n / 2) * 525; $g.CopyFromScreen($b.Right - 745, $b.Bottom - 520, $x, $y, (New-Object System.Drawing.Size 745, 520)); $script:n++ }
function Win { $r = New-Object U+R; $h = [U]::FindWindow([NullString]::Value, "Claude Meter"); [U]::GetWindowRect($h, [ref]$r) | Out-Null; Write-Host "window $($r.L),$($r.T) $($r.Ri),$($r.B) visible $([U]::IsWindowVisible($h))"; $r }
function To($x, $y) { [U]::SetCursorPos($x, $y) | Out-Null; [U]::mouse_event(1, 1, 0, 0, 0); Start-Sleep -Milliseconds 150 }
function Click { [U]::mouse_event(2, 0, 0, 0, 0); Start-Sleep -Milliseconds 60; [U]::mouse_event(4, 0, 0, 0, 0) }
function Right { [U]::mouse_event(8, 0, 0, 0, 0); Start-Sleep -Milliseconds 60; [U]::mouse_event(16, 0, 0, 0, 0) }
Write-Host "screen $b"
(New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1
Get-Process SystemPropertiesPerformance, SystemSettingsAdminFlows -ErrorAction SilentlyContinue | Stop-Process
Get-Process msedge -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1
$p = Start-Process out\ClaudeMeter.exe -PassThru; Start-Sleep 13
$r = Win; $cx = [int](($r.L + $r.Ri) / 2); $cy = [int](($r.T + $r.B) / 2)
$c = [System.Drawing.Graphics]::FromImage($sheet); $keys = [System.Windows.Forms.SendKeys]
$size = New-Object System.Drawing.Size 745, 520
$wx = [int](($b.Width - 722) / 2); $wy = [int](($b.Height - 48 - 480) / 2)

function Menu($up) { $r = Win; To ($r.L + 20) ([int](($r.T + $r.B) / 2)); Right; Start-Sleep 1; $keys::SendWait("{UP $up}"); Start-Sleep -Milliseconds 300 }
function Center($w, $h, $x, $y) { $a = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea; $c.CopyFromScreen([int](($a.Width - 745) / 2), [int](($a.Height - 520) / 2), $x, $y, $size) }
$wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
$wx = [int](($wa.Width - 722) / 2); $wy = [int](($wa.Height - 526) / 2)

Start-Sleep 12; Write-Host "SWITCHED $((Get-Content "$cfg\settings.json" | ConvertFrom-Json).Theme)"
$wy = [int](($wa.Height - 526) / 2)
Menu 13; Shot menu; $keys::SendWait("{ENTER}"); Start-Sleep 2; Center 0 0 750 0
To ($wx + 580) ($wy + 88); Click; Start-Sleep 1; To ($wx + 190) ($wy + 158); Click; Start-Sleep 1; To ($wx + 44) ($wy + 488); Click; Start-Sleep 1; Center 0 0 0 525
$keys::SendWait("{ESC}"); Start-Sleep 1
function Cpu($name) { $a = (Get-Process -Id $p.Id).CPU; Start-Sleep 8; $z = (Get-Process -Id $p.Id); Write-Host ("CPU $name {0:n1}% of one core, memory {1:n0} MB, handles {2}" -f (($z.CPU - $a) / 8 * 100), ($z.WorkingSet64 / 1MB), $z.HandleCount) }
To 300 200; Cpu strip
$script:n = 3; Shot strip
$r = Win; To ([int](($r.L + $r.Ri) / 2)) $cy; Click; Start-Sleep 1; To 300 200; Cpu bar
for ($q = 0; $q -lt 6; $q++) { $c.CopyFromScreen($b.Right - 745, $b.Bottom - 135, 0, 1050 + $q * 90, (New-Object System.Drawing.Size 745, 88)); Start-Sleep -Milliseconds 300 }
$r = Win; To ($r.L + 60) ($r.T + 30); Right; Start-Sleep 1; $keys::SendWait("{UP 12}"); Start-Sleep -Milliseconds 400; $keys::SendWait("{ENTER}"); Start-Sleep 1; To 300 200; Cpu still
Cpu still2
$script:n = 5; Shot still
Get-Content "$cfg\settings.json"; Get-Content "$bin\log.txt"
Write-Host "alive $(-not $p.HasExited) cpu $((Get-Process -Id $p.Id).CPU)"

Get-Process -Id $p.Id | Out-Null
function Send($name, $bmp, $fmt) { $m = New-Object System.IO.MemoryStream; $bmp.Save($m, $fmt); $t = [Convert]::ToBase64String($m.ToArray()); for ($j = 0; $j -lt $t.Length; $j += 4000) { "PIC-$name " + $t.Substring($j, [Math]::Min(4000, $t.Length - $j)) } }
Send screen $sheet ([System.Drawing.Imaging.ImageFormat]::Jpeg)
Add-Type -AssemblyName System.IO.Compression.FileSystem
Get-ChildItem out\pictures | ? { $_.Name -notmatch "strip1|_bar|move|clear|dial|note|_strip|proj|strip" } | Remove-Item
[System.IO.Compression.ZipFile]::CreateFromDirectory("$PWD\out\pictures", "$PWD\pics.zip")
$t = [Convert]::ToBase64String([IO.File]::ReadAllBytes("$PWD\pics.zip")); for ($j = 0; $j -lt $t.Length; $j += 8000) { "PIC-zip " + $t.Substring($j, [Math]::Min(8000, $t.Length - $j)) }
