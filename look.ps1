$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -property installationPath
$bin = "$env:USERPROFILE\.local\bin"; New-Item -ItemType Directory -Force $bin | Out-Null
& "$vs\MSBuild\Current\Bin\Roslyn\csc.exe" -nologo "-out:$bin\claude.exe" tests\Fake.cs
"61" | Set-Content "$bin\mode.txt"
$cfg = "$env:APPDATA\ClaudeMeter"; New-Item -ItemType Directory -Force $cfg | Out-Null
'{"InTray":true}' | Set-Content "$cfg\settings.json"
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
$p = Start-Process out\ClaudeMeter.exe -PassThru; Start-Sleep 13
$r = Win; $cx = [int](($r.L + $r.Ri) / 2); $cy = [int](($r.T + $r.B) / 2)
To $cx $cy; To ($cx + 2) $cy; Start-Sleep -Milliseconds 700; Shot hover
Right; Start-Sleep -Milliseconds 900; To ($cx + 20) ($cy - 398); Start-Sleep -Milliseconds 900; Shot menu
[System.Windows.Forms.SendKeys]::SendWait("{ESC}{ESC}"); Start-Sleep 1
To $cx $cy; [U]::mouse_event(2, 0, 0, 0, 0); foreach ($d in 40, 90, 150) { To ($cx - $d) $cy }; [U]::mouse_event(4, 0, 0, 0, 0); Start-Sleep 1; Win | Out-Null
To 30 ($b.Bottom - 24); Click; Start-Sleep 2; To 30 ($b.Bottom - 24); Click; Start-Sleep 2; Shot afterStart
$r = Win; To ([int](($r.L + $r.Ri) / 2)) $cy; Right; Start-Sleep 1; To ([int](($r.L + $r.Ri) / 2) + 30) ($cy - 346); Start-Sleep 1; Shot sub
[System.Windows.Forms.SendKeys]::SendWait("{ESC}{ESC}"); Start-Sleep 1
To ([int](($r.L + $r.Ri) / 2)) $cy; Click; Start-Sleep 1; $r = Win
To ($r.L + 60) ($r.T + 30); Right; Start-Sleep 1; [System.Windows.Forms.SendKeys]::SendWait("{UP}{UP}{UP}{UP}{UP}"); Start-Sleep -Milliseconds 500; Shot menu2
[System.Windows.Forms.SendKeys]::SendWait("{ENTER}"); Start-Sleep 2
$c = [System.Drawing.Graphics]::FromImage($sheet); $c.CopyFromScreen([int]($b.Width / 2 - 372), [int]($b.Height / 2 - 260), 750, 1050, (New-Object System.Drawing.Size 745, 520)); 
[System.Windows.Forms.SendKeys]::SendWait("{ESC}"); Start-Sleep 1
To ($r.L + 60) ($r.T + 30); Right; Start-Sleep 1; [System.Windows.Forms.SendKeys]::SendWait("{UP}{UP}{UP}{UP}{ENTER}"); Start-Sleep 2
$c.CopyFromScreen([int]($b.Width / 2 - 372), [int]($b.Height / 2 - 260), 0, 1575, (New-Object System.Drawing.Size 745, 520))
Get-Content "$cfg\settings.json"; Get-Content "$bin\log.txt"
Write-Host "alive $(-not $p.HasExited) cpu $((Get-Process -Id $p.Id).CPU)"
$enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | ? MimeType -eq "image/jpeg"
$ep = New-Object System.Drawing.Imaging.EncoderParameters 1; $ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]85)
$m = New-Object System.IO.MemoryStream; $sheet.Save($m, $enc, $ep); $t = [Convert]::ToBase64String($m.ToArray())
for ($j = 0; $j -lt $t.Length; $j += 4000) { "PIC " + $t.Substring($j, [Math]::Min(4000, $t.Length - $j)) }
