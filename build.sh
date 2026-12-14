#!/bin/sh
# Builds Bark Park.exe (for .NET Framework 4.8, built into Windows 10 and 11), runs the tests,
# and builds the installer. Needs Mono (mcs) and NSIS (makensis).
set -e
cd "$(dirname "$0")"
R=/usr/lib/mono/4.8-api
VERSION=$(sed -n 's/.*Version = "\([0-9.]*\)".*/\1/p' src/Mastodon.cs)
mkdir -p build dist
REFS="-nostdlib -r:$R/mscorlib.dll -r:$R/System.dll -r:$R/System.Core.dll -r:$R/System.Net.Http.dll -r:$R/System.Runtime.Serialization.dll -r:$R/System.Xml.dll -r:$R/System.Security.dll -r:$R/Microsoft.CSharp.dll -r:$R/Facades/netstandard.dll -r:$R/Facades/System.Runtime.dll -r:$R/Facades/System.IO.dll -r:lib/WTelegramClient.dll -r:lib/Concentus.dll -r:lib/Concentus.Oggfile.dll -r:lib/NLayer.dll"
mcs -langversion:7 $REFS -out:build/tests.exe src/Strings.cs src/Emoji.cs src/MediaFiles.cs src/HotkeyText.cs src/Model.cs src/PostText.cs src/Mastodon.cs src/MastodonStream.cs src/BrowserAnswer.cs src/Item.cs src/Filters.cs src/Timeline.cs src/TelegramData.cs src/TelegramMap.cs src/Telegram.cs tests/TelegramTests.cs tests/Tests.cs
cp lib/*.dll build/
cp "help/Bark Park Help.html" build/
mono build/tests.exe
# Bark Park's own Telegram api_id and api_hash (telegram-app.txt: id on line 1, hash on line 2; git ignores it).
# Without it, the sign-in asks people for their own.
KEY_ID=0; KEY_HASH=""
if [ -f telegram-app.txt ]; then
  KEY_ID=$(grep -v '^[[:space:]]*$' telegram-app.txt | sed -n 1p | tr -d '[:space:]')
  KEY_HASH=$(grep -v '^[[:space:]]*$' telegram-app.txt | sed -n 2p | tr -d '[:space:]' | tr 'A-F' 'a-f')
fi
printf '// Made by build.sh from telegram-app.txt. Not kept in git.\nnamespace BarkPark { static class TelegramAppKey { public const int Id = %s; public const string Hash = "%s"; } }\n' "$KEY_ID" "$KEY_HASH" > src/TelegramAppKey.g.cs
mcs -target:winexe -langversion:7 -optimize+ -win32icon:src/BarkPark.ico $REFS -r:$R/System.Windows.Forms.dll -r:$R/System.Drawing.dll -r:$R/Accessibility.dll \
  -out:"build/Bark Park.exe" src/*.cs
cp src/App.config "build/Bark Park.exe.config"
makensis -V2 -DVERSION="$VERSION" -DBUILD="$(pwd)/build" -DOUTDIR="$(pwd)/dist" -DICON="$(pwd)/src/BarkPark.ico" installer/BarkPark.nsi
# The two files for a GitHub release, which the updater reads. GitHub dislikes spaces in names.
# A release without the Telegram key would make everyone signing in fetch their own, so no release files without it
# (3.11 to 3.15 went out that way). tools/key-from-release.sh gets the key back from a release that has it.
if [ "$KEY_ID" = 0 ]; then
  rm -f dist/update.json "dist/BarkPark-Setup-$VERSION.exe"
  echo "WARNING: no telegram-app.txt, so this build has no Telegram key. Not for release." >&2
  exit 1
fi
ASSET="BarkPark-Setup-$VERSION.exe"
cp "dist/Bark Park Setup $VERSION.exe" "dist/$ASSET"
SHA=$(sha256sum "dist/$ASSET" | cut -c1-64)
cat > dist/update.json <<JSON
{ "Version": "$VERSION", "InstallerUrl": "https://github.com/LittleBird319/BarkPark/releases/download/v$VERSION/$ASSET", "Sha256": "$SHA" }
JSON
echo "Built dist/Bark Park Setup $VERSION.exe"
