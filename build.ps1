# Builds ClaudeMeter.exe with the C# compiler from Visual Studio, for the .NET Framework 4.8 in Windows 10 and 11.
param([string]$Version = "0.0.7")
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$vs = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -property installationPath
$csc = Join-Path $vs "MSBuild\Current\Bin\Roslyn\csc.exe"
New-Item -ItemType Directory -Force out, out\pictures | Out-Null
(Get-Content ClaudeMeter.cs -Raw) -replace 'AssemblyVersion\("[^"]*"\)', "AssemblyVersion(`"$Version.0`")" | Set-Content out\ClaudeMeter.cs -Encoding utf8
$common = @("-nologo", "-langversion:7", "-optimize+", "-r:System.Web.Extensions.dll",
  "-resource:fonts\MeterCinzel.ttf,MeterCinzel.ttf", "-resource:fonts\ShareTechMono-Regular.ttf,ShareTechMono-Regular.ttf",
  "-resource:fonts\ChakraPetch-SemiBold.ttf,ChakraPetch-SemiBold.ttf")
& $csc @common -target:winexe -win32icon:meter.ico -out:out\ClaudeMeter.exe out\ClaudeMeter.cs Themes.cs Motion.cs ThemesWarhammer.cs ThemesAnime.cs Projects.cs
if ($LASTEXITCODE) { exit 1 }
& $csc @common -main:T -out:out\tests.exe out\ClaudeMeter.cs Themes.cs Motion.cs ThemesWarhammer.cs ThemesAnime.cs Projects.cs tests\Test.cs
if ($LASTEXITCODE) { exit 1 }
& out\tests.exe out\pictures
if ($LASTEXITCODE) { exit 1 }
