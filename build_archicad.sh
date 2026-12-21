#!/bin/bash
# Compila RefineAIken_Archicad.exe y el lanzador Refine_AI_ken.exe (.NET Framework 4.8) desde /home/claude/src
set -e
S=/home/claude/src; OUT=${1:-$S/out/archicad}; mkdir -p $OUT/tapir
D=/home/claude/tools/dnroot/lib/dotnet; export DOTNET_ROOT=$D PATH=$D:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1
M=/home/claude/tools/monoroot/lib/mono/4.8-api
CSC="dotnet $(ls -d $D/sdk/*/Roslyn/bincore)/csc.dll -nologo -nostdlib -noconfig -langversion:7.3 -optimize+ -nowarn:1701,1702,4014"
$CSC -target:winexe -win32icon:$S/Archicad/app.ico -out:$OUT/RefineAIken_Archicad.exe -r:$M/mscorlib.dll -r:$M/System.dll -r:$M/System.Core.dll -r:$M/System.Net.Http.dll -r:$M/System.Windows.Forms.dll -r:$M/System.Drawing.dll \
  $(find $S/Core $S/UI $S/Archicad -name "*.cs")
cp $S/Archicad/app.config $OUT/RefineAIken_Archicad.exe.config
$CSC -target:exe -win32icon:$S/Archicad/app.ico -out:$OUT/tapir/Refine_AI_ken.exe -r:$M/mscorlib.dll -r:$M/System.dll $S/Launcher/*.cs
