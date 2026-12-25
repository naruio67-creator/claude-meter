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
$docs = [Environment]::GetFolderPath("MyDocuments")
New-Item -ItemType Directory -Force "$docs\Claude Projects", "$docs\Claude Meter\Projects" | Out-Null
[IO.File]::WriteAllText("$docs\Claude Projects\Claude Meter.md", "- [x] a`n- [x] b`n- [ ] c`n")
'[{"cwd":"C:\\\\work\\\\site","kind":"interactive","pid":7,"sessionId":"s1","name":"Fix the login page","status":"busy"}]' | Set-Content "$bin\chats.json"
$p = Start-Process out\ClaudeMeter.exe -PassThru; Start-Sleep 13
$r = Win; $cx = [int](($r.L + $r.Ri) / 2); $cy = [int](($r.T + $r.B) / 2)
$c = [System.Drawing.Graphics]::FromImage($sheet); $keys = [System.Windows.Forms.SendKeys]
$size = New-Object System.Drawing.Size 745, 520
$wx = [int](($b.Width - 722) / 2); $wy = [int](($b.Height - 48 - 480) / 2)
$r = Win; $cx = [int](($r.L + $r.Ri) / 2); $cy = [int](($r.T + $r.B) / 2); $script:n = 0
To 300 200; Shot one; Start-Sleep 9; Shot two
[IO.File]::WriteAllText("$docs\Claude Meter\Projects\Kitchen job.md", "- [x] a`n- [ ] b`n")
'[{"cwd":"C:\\\\work\\\\site","kind":"interactive","pid":7,"sessionId":"s1","name":"Fix the login page","status":"waiting"}]' | Set-Content "$bin\chats.json"
Start-Sleep 75
To $cx $cy; To ($cx + 2) $cy; Start-Sleep -Milliseconds 700; Shot hover
Right; Start-Sleep 1; $keys::SendWait("{UP 6}{ENTER}"); Start-Sleep 2; $c.CopyFromScreen([int]($b.Width / 2 - 372), [int]($b.Height / 2 - 284), 750, 525, $size); $script:n = 4
$keys::SendWait("{ESC}"); Start-Sleep 1; To $cx $cy; Click; Start-Sleep 1; To 300 200; Shot bar; Start-Sleep 8; Shot bar2; Start-Sleep 8; Shot bar3
Get-ChildItem "$cfg\Projects" | % { "ok: kept $($_.Name)" }; "ok: old folder there: $(Test-Path "$docs\Claude Projects"), inbox there: $(Test-Path "$docs\Claude Meter\Projects")"
Get-Content "$cfg\settings.json"; Get-Content "$bin\log.txt"
Write-Host "alive $(-not $p.HasExited) cpu $((Get-Process -Id $p.Id).CPU)"
$enc = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | ? MimeType -eq "image/jpeg"
$ep = New-Object System.Drawing.Imaging.EncoderParameters 1; $ep.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]85)
$m = New-Object System.IO.MemoryStream; $sheet.Save($m, $enc, $ep); $t = [Convert]::ToBase64String($m.ToArray())
for ($j = 0; $j -lt $t.Length; $j += 4000) { "PIC " + $t.Substring($j, [Math]::Min(4000, $t.Length - $j)) }
