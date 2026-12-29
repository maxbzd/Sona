#!/bin/bash
# Build a self-contained universal app using only system frameworks.
set -euo pipefail
cd "$(dirname "$0")/.."
root=$PWD
work="$root/macos/build"
app="$work/Sona.app"
contents="$app/Contents"
mkdir -p "$contents"/{MacOS,Resources} "$root/dist" "$work/visual"
export MACOSX_DEPLOYMENT_TARGET=13.0
cp macos/Info.plist "$contents/Info.plist"
cp windows/bridge.js "$contents/Resources/bridge.js"
python3 tools/build_pages.py --desktop-entry "$contents/Resources/player.html"
sources=(macos/{App,Identity,Smoke,Status,main}.swift)
build_player() {
    xcrun swiftc -swift-version 5 -target "$1-apple-macosx13.0" -O -module-name Sona \
      -framework AppKit -framework WebKit -framework SwiftUI -framework QuartzCore \
      "$3" -o "$2" "${sources[@]}"
}
if [[ "$*" == *--check* ]]; then
    plutil -replace CFBundleIdentifier -string io.github.maxbzd.Sona.testing "$contents/Info.plist"
    build_player "$(uname -m)" "$contents/MacOS/Sona" -DSONA_SMOKE
    codesign --force --sign - --timestamp=none "$app"
    (
      cd "$work"
      python3 - <<'PY'
import subprocess, sys
run = subprocess.run(['Sona.app/Contents/MacOS/Sona'], timeout=115, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
print(run.stdout)
ok = run.returncode == 0 and 'PASS WKWebView' in run.stdout
for line in run.stdout.splitlines():
    if line.startswith(('FAIL ', 'PASS ')):
        print(('::notice::' if ok else '::error::') + line)
sys.exit(0 if ok else 1)
PY
    )
    cp macos/Info.plist "$contents/Info.plist"
fi
build_player arm64 "$work/arm64" -whole-module-optimization
build_player x86_64 "$work/x86_64" -whole-module-optimization
xcrun lipo -create "$work/arm64" "$work/x86_64" -output "$contents/MacOS/Sona"
xcrun lipo "$contents/MacOS/Sona" -verify_arch arm64 x86_64
mkdir -p "$work/Sona.iconset"
xcrun swiftc -swift-version 5 -framework AppKit -framework QuartzCore -framework CoreText -framework ImageIO \
    macos/Identity.swift macos/Artwork.swift -o "$work/render"
"$work/render" "$work"
iconutil -c icns "$work/Sona.iconset" -o "$contents/Resources/Sona.icns"
codesign --force --sign - --timestamp=none "$app"
codesign --verify --strict --deep --verbose "$app"
plutil -lint "$contents/Info.plist"
du -sh "$app"
dmgbuild -s macos/volume.py -D app="$app" "Sona" "$root/dist/Sona-macOS.dmg"
dmg="$root/dist/Sona-macOS.dmg"
hdiutil verify "$dmg"
if [[ "$*" == *--check* ]]; then
    volume="$(mktemp -d "$work/test.XXXXXX")"
    hdiutil attach "$dmg" -readonly -nobrowse -mountpoint "$volume"
    trap 'hdiutil detach "$volume"' EXIT
    test "$(readlink "$volume/Applications")" = /Applications
    test -s "$volume/.background.tiff"
    test -s "$volume/Sona.app/Contents/Resources/Sona.icns"
    test -s "$volume/Sona.app/Contents/Resources/player.html"
    codesign --verify --deep --strict --verbose "$volume/Sona.app"
    xcrun lipo "$volume/Sona.app/Contents/MacOS/Sona" -verify_arch arm64 x86_64
    cmp "$contents/MacOS/Sona" "$volume/Sona.app/Contents/MacOS/Sona"
    hdiutil detach "$volume"
    trap - EXIT
    echo "::notice::Verified mounted image, Applications alias, Retina artwork, ad hoc signature and both architectures. $(stat -f %z "$dmg") bytes."
fi
(
    cd dist
    shasum -a 256 Sona-macOS.dmg | tee SHA256-Mac.txt
)
