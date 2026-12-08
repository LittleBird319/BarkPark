#!/bin/sh
# Builds Bark Park.exe (for .NET Framework 4.8, built into Windows 10 and 11), runs the tests,
# and builds the installer. Needs Mono (mcs) and NSIS (makensis).
set -e
cd "$(dirname "$0")"
R=/usr/lib/mono/4.8-api
VERSION=$(sed -n 's/.*Version = "\([0-9.]*\)".*/\1/p' src/Mastodon.cs)
mkdir -p build dist
REFS="-nostdlib -r:$R/mscorlib.dll -r:$R/System.dll -r:$R/System.Core.dll -r:$R/System.Net.Http.dll -r:$R/System.Runtime.Serialization.dll -r:$R/System.Xml.dll -r:$R/System.Security.dll"
mcs -langversion:7 $REFS -out:build/tests.exe src/Strings.cs src/Model.cs src/PostText.cs src/Mastodon.cs src/BrowserAnswer.cs src/Order.cs tests/Tests.cs
mono build/tests.exe
mcs -target:winexe -langversion:7 -optimize+ $REFS -r:$R/System.Windows.Forms.dll -r:$R/System.Drawing.dll -r:$R/Accessibility.dll \
  -out:"build/Bark Park.exe" src/*.cs
cp src/App.config "build/Bark Park.exe.config"
makensis -V2 -DVERSION="$VERSION" -DBUILD="$(pwd)/build" -DOUTDIR="$(pwd)/dist" installer/BarkPark.nsi
echo "Built dist/Bark Park Setup $VERSION.exe"
