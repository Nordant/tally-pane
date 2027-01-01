#!/bin/sh
# Builds ../TallyPane.exe on Linux. On Windows use: dotnet build src -c Release
# Debian/Ubuntu packages: dotnet-sdk-8.0 (csc), mono-devel (reference assemblies), binutils-mingw-w64-x86-64 and gcc-mingw-w64-x86-64 (windres).
set -e
cd "$(dirname "$0")"
REF=/usr/lib/mono/4.7.2-api
CSC=$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | tail -1)
x86_64-w64-mingw32-windres -c 65001 -O res app.rc -o app.res
dotnet "$CSC" -noconfig -nostdlib -nologo -langversion:5 -target:winexe -platform:anycpu -optimize+ -deterministic+ -codepage:65001 \
  -out:../TallyPane.exe -win32res:app.res -r:$REF/mscorlib.dll -r:$REF/System.dll -r:$REF/System.Core.dll \
  -r:$REF/System.Drawing.dll -r:$REF/System.Windows.Forms.dll -r:$REF/System.IO.Compression.dll *.cs
rm app.res
