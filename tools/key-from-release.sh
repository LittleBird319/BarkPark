#!/bin/sh
# Writes telegram-app.txt (git ignores it) from the Telegram key inside one of Bark Park's own released
# installers, for building on a machine that doesn't have the file. The key is never printed.
#   sh tools/key-from-release.sh 3.10
# Needs curl, 7z and Mono.
set -e
cd "$(dirname "$0")/.."
ROOT=$(pwd)
V=${1:?usage: key-from-release.sh VERSION}
T=$(mktemp -d)
trap 'rm -rf "$T"' EXIT
curl -sfSL -o "$T/setup.exe" "https://github.com/LittleBird319/BarkPark/releases/download/v$V/BarkPark-Setup-$V.exe"
7z x -y -o"$T/x" "$T/setup.exe" >/dev/null
cat > "$T/k.cs" <<'CS'
class K { static int Main(string[] a) {
  var t = System.Reflection.Assembly.LoadFile(a[0]).GetType("BarkPark.TelegramAppKey");
  if (t == null) return 1;
  int id = (int)t.GetField("Id").GetRawConstantValue(); string hash = (string)t.GetField("Hash").GetRawConstantValue();
  if (id <= 0 || hash.Length != 32) return 1;
  System.IO.File.WriteAllText(a[1], id + "\n" + hash + "\n"); return 0; } }
CS
mcs -out:"$T/k.exe" "$T/k.cs"
if mono "$T/k.exe" "$(find "$T/x" -name 'Bark Park.exe' | head -1)" "$ROOT/telegram-app.txt"; then echo "telegram-app.txt written from $V"
else echo "Version $V has no Telegram key built in." >&2; exit 1; fi
