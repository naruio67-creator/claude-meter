#!/bin/sh
# Builds ClaudeMeter.exe for Windows 10/11 (.NET Framework 4.8, which Windows already includes).
# Usage: build.sh <folder with the .NET Framework 4.8 reference assemblies> <output folder>
set -e
cd "$(dirname "$0")"
mcs -langversion:7 -optimize+ -platform:anycpu -target:winexe -nostdlib -noconfig -lib:"$1" \
  -r:mscorlib.dll -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll \
  -win32icon:meter.ico -resource:fonts/MeterCinzel.ttf,MeterCinzel.ttf -resource:fonts/ShareTechMono-Regular.ttf,ShareTechMono-Regular.ttf \
  -resource:fonts/ChakraPetch-SemiBold.ttf,ChakraPetch-SemiBold.ttf \
  -out:"$2/ClaudeMeter.exe" ClaudeMeter.cs Themes.cs Motion.cs ThemesWarhammer.cs ThemesAnime.cs Projects.cs
