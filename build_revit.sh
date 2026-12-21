#!/bin/bash
# Compila RefineAIken.dll (Revit 2025+, .NET 8) desde /home/claude/src
set -e
S=/home/claude/src; OUT=${1:-$S/out/revit}; mkdir -p $OUT
D=/home/claude/tools/dnroot/lib/dotnet; export DOTNET_ROOT=$D PATH=$D:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1
REF8=/home/claude/tools/dn8root/lib/dotnet/packs/Microsoft.NETCore.App.Ref/8.0.34/ref/net8.0
M=/home/claude/tools/monoroot/lib/mono/4.8-api
R=$(ls $REF8/*.dll | grep -v System.Drawing.Primitives | sed 's/^/-r:/' | tr '\n' ' ')
dotnet $(ls -d $D/sdk/*/Roslyn/bincore)/csc.dll -nologo -nostdlib -target:library -langversion:7.3 -optimize+ -nowarn:1701,1702 \
  -out:$OUT/RefineAIken.dll $R -r:$M/System.Windows.Forms.dll -r:$M/System.Drawing.dll -r:$S/stubs/RevitAPI.dll -r:$S/stubs/RevitAPIUI.dll \
  $(find $S/Core $S/UI $S/Revit -name "*.cs")
