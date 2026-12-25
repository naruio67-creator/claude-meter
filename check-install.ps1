# Installs the setup file, starts the app, checks that it runs, then uninstalls. Meant for the build machine.
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
function Need($ok, $what) { if (-not $ok) { throw "Failed: $what" }; Write-Host "ok: $what" }
$app = "$env:LOCALAPPDATA\Programs\Claude Meter"
Start-Process out\ClaudeMeterSetup.exe "/VERYSILENT /SUPPRESSMSGBOXES /TASKS=startup" -Wait
Need (Test-Path "$app\ClaudeMeter.exe") "setup installs the app"
Need ((Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Run).ClaudeMeter -eq "`"$app\ClaudeMeter.exe`"") "starts with Windows when chosen"
New-Item -ItemType Directory -Force out\swap | Out-Null
Copy-Item out\tests.exe out\swap\old.exe
$fresh = (Resolve-Path out\ClaudeMeter.exe).Path
$hash = (Get-FileHash $fresh -Algorithm SHA256).Hash
$s = Start-Process "$PSScriptRoot\out\swap\old.exe" "swap `"$fresh`" $hash" -PassThru -Wait
Need ($s.ExitCode -eq 0 -and (Get-FileHash out\swap\old.exe).Hash -eq $hash) "an update replaces the running app and refuses a damaged download"
$p = Start-Process "$app\ClaudeMeter.exe" -PassThru
Start-Sleep 12
Need (-not $p.HasExited) "app keeps running"
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$shot = New-Object System.Drawing.Bitmap $b.Width, $b.Height
[System.Drawing.Graphics]::FromImage($shot).CopyFromScreen(0, 0, 0, 0, $shot.Size)
$shot.Save("$PSScriptRoot\out\pictures\screen.png")
$second = Start-Process "$app\ClaudeMeter.exe" -PassThru
Start-Sleep 4
Need $second.HasExited "a second copy closes itself"
Stop-Process $p -Force
Start-Sleep 2
Start-Process "$app\unins000.exe" "/VERYSILENT /SUPPRESSMSGBOXES" -Wait
Start-Sleep 4
Need (-not (Test-Path "$app\ClaudeMeter.exe")) "uninstall removes the app"
Need (-not (Get-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Run).ClaudeMeter) "uninstall removes the startup entry"
