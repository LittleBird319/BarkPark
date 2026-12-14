# Builds Bark Park on Windows: runs the tests, builds Bark Park.exe and the installer, and writes
# dist\update.json for the release. The same steps as build.sh, for Windows.
# Needs Mono (winget install Mono.Mono) and NSIS (winget install NSIS.NSIS).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
#
# To release: set the version in src\Mastodon.cs, add a section to README.md, build, commit and push, then
#   gh release create vX.Y dist/BarkPark-Setup-X.Y.exe dist/update.json --target main --title "Bark Park X.Y" --notes-file notes.md --latest
# The updater reads update.json from the latest release.
param([string]$Repo = $PSScriptRoot)
$ErrorActionPreference = 'Stop'
Set-Location $Repo
$mono = 'C:\Program Files\Mono'
$R = "$mono\lib\mono\4.8-api"
$mcs = "$mono\bin\mcs.bat"
$version = ([regex]::Match((Get-Content src\Mastodon.cs -Raw), 'Version = "([0-9.]+)"')).Groups[1].Value
New-Item -ItemType Directory -Force build, dist | Out-Null
$refs = @('-nostdlib', "-r:$R\mscorlib.dll", "-r:$R\System.dll", "-r:$R\System.Core.dll", "-r:$R\System.Net.Http.dll",
  "-r:$R\System.Runtime.Serialization.dll", "-r:$R\System.Xml.dll", "-r:$R\System.Security.dll", "-r:$R\Microsoft.CSharp.dll",
  "-r:$R\Facades\netstandard.dll", "-r:$R\Facades\System.Runtime.dll", "-r:$R\Facades\System.IO.dll", '-r:lib\WTelegramClient.dll', '-r:lib\Concentus.dll', '-r:lib\Concentus.Oggfile.dll', '-r:lib\NLayer.dll')

# Tests: the parts that don't need a window.
$testSrc = 'Strings','Emoji','MediaFiles','HotkeyText','Model','PostText','Mastodon','BrowserAnswer','Item','Filters','Timeline','TelegramData','TelegramMap','Telegram' | ForEach-Object { "src\$_.cs" }
& $mcs -langversion:7 @refs -out:build\tests.exe @testSrc tests\TelegramTests.cs tests\Tests.cs
if ($LASTEXITCODE) { throw "tests did not compile" }
Copy-Item lib\*.dll build\
Copy-Item "help\Bark Park Help.html" build\
# The libraries need the app's binding redirects to load under .NET Framework.
Copy-Item src\App.config build\tests.exe.config
Push-Location build; & "$mono\bin\mono.exe" tests.exe; $t = $LASTEXITCODE; Pop-Location
if ($t) { throw "tests failed" }

# Bark Park's own Telegram api_id and api_hash, so people only type their phone number to sign in.
# They live in telegram-app.txt beside this script (line 1 the api_id, line 2 the api_hash, from my.telegram.org),
# which git ignores so they stay out of the public source. Without it, the sign-in asks for your own.
$keyId = 0; $keyHash = ''
if (Test-Path telegram-app.txt) {
  $k = @(Get-Content telegram-app.txt | ForEach-Object { $_.Trim() } | Where-Object { $_ })
  if ($k.Count -ge 2 -and $k[0] -match '^\d+$' -and $k[1] -match '^[0-9a-fA-F]{32}$') { $keyId = [int]$k[0]; $keyHash = $k[1].ToLowerInvariant() }
  else { throw "telegram-app.txt should have the api_id on line 1 and the 32-character api_hash on line 2" }
} else { Write-Warning "No telegram-app.txt: this build asks people for their own api_id and api_hash." }
$keyCs = "// Made by build.ps1 from telegram-app.txt. Not kept in git.`nnamespace BarkPark { static class TelegramAppKey { public const int Id = $keyId; public const string Hash = `"$keyHash`"; } }`n"
[IO.File]::WriteAllText("$Repo\src\TelegramAppKey.g.cs", $keyCs)

# The app.
$app =Get-ChildItem src\*.cs | ForEach-Object { 'src\' + $_.Name }
& $mcs -target:winexe -langversion:7 -optimize+ -win32icon:src\BarkPark.ico @refs "-r:$R\System.Windows.Forms.dll" "-r:$R\System.Drawing.dll" "-r:$R\Accessibility.dll" '-out:build\Bark Park.exe' @app
if ($LASTEXITCODE) { throw "app did not compile" }
Remove-Item build\tests.exe, build\tests.exe.config
Copy-Item src\App.config 'build\Bark Park.exe.config'

# The installer. NSIS on Windows can't find files through forward-slash paths, so a temporary copy uses backslashes.
$nsi = [regex]::Replace((Get-Content installer\BarkPark.nsi -Raw), '"\$\{(BUILD|OUTDIR)\}/[^"]*"', { param($m) $m.Value.Replace('/', '\') })
$tmp = "$Repo\installer\BarkPark.windows.nsi"
[IO.File]::WriteAllText($tmp, $nsi, (New-Object Text.UTF8Encoding $true))
& 'C:\Program Files (x86)\NSIS\makensis.exe' -V2 "-DVERSION=$version" "-DBUILD=$Repo\build" "-DOUTDIR=$Repo\dist" "-DICON=$Repo\src\BarkPark.ico" $tmp
$n = $LASTEXITCODE
Remove-Item $tmp
if ($n) { throw "installer failed" }

# The two files for a GitHub release, which the updater reads. GitHub dislikes spaces in names.
$asset = "BarkPark-Setup-$version.exe"
Copy-Item "dist\Bark Park Setup $version.exe" "dist\$asset" -Force
$sha = (Get-FileHash "dist\$asset" -Algorithm SHA256).Hash.ToLowerInvariant()
$json = '{ "Version": "' + $version + '", "InstallerUrl": "https://github.com/LittleBird319/BarkPark/releases/download/v' + $version + '/' + $asset + '", "Sha256": "' + $sha + '" }'
[IO.File]::WriteAllText("$Repo\dist\update.json", $json + "`n")
"Built dist\$asset ($version)"
