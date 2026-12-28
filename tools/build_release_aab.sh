#!/bin/bash
# Builds the signed release App Bundle. Passwords are typed here, never stored.
set -euo pipefail
cd "$(dirname "$0")/.."

# Use your saved signing settings if present; otherwise ask.
creds="$HOME/Documents/PaintMaze Signing/credentials.env"
if [ -f "$creds" ]; then set -a; source "$creds"; set +a; fi
: "${PAINTMAZE_KEYSTORE_PATH:=$HOME/.android-keys/paintmaze-upload.jks}"
: "${PAINTMAZE_KEYSTORE_ALIAS:=paintmaze-upload}"
if [ -z "${PAINTMAZE_KEYSTORE_PASSWORD:-}" ]; then
  read -rsp "Keystore password: " PAINTMAZE_KEYSTORE_PASSWORD; echo
fi
: "${PAINTMAZE_KEY_ALIAS_PASSWORD:=$PAINTMAZE_KEYSTORE_PASSWORD}"
export PAINTMAZE_KEYSTORE_PATH PAINTMAZE_KEYSTORE_ALIAS
export PAINTMAZE_KEYSTORE_PASSWORD PAINTMAZE_KEY_ALIAS_PASSWORD
echo "Signing with: $PAINTMAZE_KEYSTORE_PATH"

fingerprint() { keytool -printcert -jarfile "$1" 2>/dev/null | awk '/SHA256:/{print $2; exit}'; }
command -v keytool >/dev/null && keytool -help >/dev/null 2>&1 ||
  export PATH="/Applications/Unity/Hub/Editor/$(awk '/^m_EditorVersion:/{print $2}' ProjectSettings/ProjectVersion.txt)/PlaybackEngines/AndroidPlayer/OpenJDK/bin:$PATH"

version=$(awk '/bundleVersion:/{print $2}' ProjectSettings/ProjectSettings.asset)
editor=$(awk '/^m_EditorVersion:/{print $2}' ProjectSettings/ProjectVersion.txt)
log=build/release-aab.log
mkdir -p build
rm -f build/PaintMaze-release.aab.previous
[ -f build/PaintMaze-release.aab ] && mv build/PaintMaze-release.aab build/PaintMaze-release.aab.previous

echo "Building version $version. This takes several minutes..."
"/Applications/Unity/Hub/Editor/$editor/Unity.app/Contents/MacOS/Unity" \
  -batchmode -quit -projectPath "$PWD" -buildTarget Android \
  -executeMethod PaintMaze.EditorTools.BuildTool.BuildAndroidAppBundle \
  -logFile "$log" || { echo "Build failed. See $log"; exit 1; }

ls -lh build/PaintMaze-release.aab

if [ -f build/PaintMaze-release.aab.previous ]; then
  if [ "$(fingerprint build/PaintMaze-release.aab)" = "$(fingerprint build/PaintMaze-release.aab.previous)" ]; then
    echo "OK: signed with the same key as the previous release."
  else
    echo "WARNING: signing key differs from the previous release. Do not upload."
    exit 1
  fi
fi
