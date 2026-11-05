#!/usr/bin/env bash
# Re:Zero Authorities - one-click build + install for Linux / macOS (Windows: double-click build.bat).
# Usage: ./build.sh [--rimworld "/path/to/RimWorld"] [--version 1.6|1.7] [--no-install]
set -u
MOD_DIR="$(cd "$(dirname "$0")" && pwd)"
MOD_NAME="ReZeroAuthorities"
SAVED="$MOD_DIR/rimworld_path.txt"
RW=""; VERSION=""; INSTALL=1

while [ $# -gt 0 ]; do
  case "$1" in
    --rimworld) RW="$2"; shift 2 ;;
    --version) VERSION="$2"; shift 2 ;;
    --no-install) INSTALL=0; shift ;;
    *) echo "unknown option $1"; exit 1 ;;
  esac
done

fail() { printf '\n\033[31m%s\033[0m\n' "$1"; exit 1; }
echo; echo "  Re:Zero - Authorities of the Witch  |  build"; echo "  --------------------------------------------"

# 1. .NET SDK
DOTNET="$(command -v dotnet || true)"
[ -z "$DOTNET" ] && [ -x "$HOME/.dotnet/dotnet" ] && DOTNET="$HOME/.dotnet/dotnet"
if [ -z "$DOTNET" ] || [ -z "$("$DOTNET" --list-sdks 2>/dev/null)" ]; then
  fail "The .NET SDK is not installed. Install it, then run ./build.sh again:

    curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0
  (macOS alternative: brew install --cask dotnet-sdk)"
fi
MAX_SDK="$("$DOTNET" --list-sdks | sed -E 's/^([0-9]+)\..*/\1/' | sort -n | tail -1)"
echo "  .NET SDK found (newest major version: $MAX_SDK)"

# 2. Find RimWorld
find_managed() {
  [ -n "$1" ] && [ -d "$1" ] || return 1
  local hit
  hit="$(find "$1" -maxdepth 6 -name Assembly-CSharp.dll -not -path "$1/Mods/*" 2>/dev/null | head -1)"
  [ -n "$hit" ] && dirname "$hit"
}

CANDS=()
[ -n "$RW" ] && CANDS+=("$RW")
[ -f "$SAVED" ] && CANDS+=("$(tr -d '\r\n' < "$SAVED")")
[ "$(basename "$(dirname "$MOD_DIR")")" = "Mods" ] && CANDS+=("$(dirname "$(dirname "$MOD_DIR")")")
for steam in "$HOME/.steam/steam" "$HOME/.local/share/Steam" "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam" "$HOME/Library/Application Support/Steam"; do
  CANDS+=("$steam/steamapps/common/RimWorld")
  vdf="$steam/steamapps/libraryfolders.vdf"
  if [ -f "$vdf" ]; then
    while IFS= read -r lib; do CANDS+=("$lib/steamapps/common/RimWorld"); done \
      < <(grep -E '"path"' "$vdf" | sed -E 's/.*"path"[[:space:]]+"([^"]+)".*/\1/')
  fi
done
CANDS+=("$HOME/GOG Games/RimWorld" "$HOME/Games/RimWorld" "/Applications/RimWorld" "$HOME/RimWorld")

RW_DIR=""; MANAGED=""
for c in "${CANDS[@]}"; do
  if m="$(find_managed "$c")"; then RW_DIR="$(cd "$c" && pwd)"; MANAGED="$m"; break; fi
done
while [ -z "$MANAGED" ]; do
  echo; echo "  Couldn't find RimWorld automatically."
  read -r -p "  Path to your RimWorld folder: " inp
  [ -z "$inp" ] && fail "No folder given."
  if m="$(find_managed "$inp")"; then RW_DIR="$(cd "$inp" && pwd)"; MANAGED="$m"; else echo "  No Assembly-CSharp.dll there, try again."; fi
done
echo "$RW_DIR" > "$SAVED"
echo "  RimWorld:  $RW_DIR"
echo "  Game DLLs: $MANAGED"

# 3. Version: 1.7 ships UnityStubs.dll next to Assembly-CSharp.dll
if [ -z "$VERSION" ]; then
  if [ -f "$MANAGED/UnityStubs.dll" ]; then VERSION=1.7; else VERSION=1.6; fi
fi
echo "  Building for RimWorld $VERSION"
if [ "$VERSION" = "1.7" ] && [ "$MAX_SDK" -lt 10 ]; then
  fail "RimWorld 1.7 needs the .NET 10 SDK (you have $MAX_SDK): curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0"
fi

# 4. Build
echo
"$DOTNET" build "$MOD_DIR/Source/ReZeroAuthorities.csproj" -c Release -nologo -v:minimal "-p:RWVersion=$VERSION" "-p:ManagedDir=$MANAGED" \
  || fail "Build failed (see above). Copy the whole output and paste it to me."
echo; echo "  Built: $MOD_DIR/$VERSION/Assemblies/$MOD_NAME.dll"

# 5. Install
if [ "$INSTALL" = 1 ]; then
  TARGET="$RW_DIR/Mods/$MOD_NAME"
  if [ "$MOD_DIR" = "$TARGET" ]; then
    echo "  Mod already lives in RimWorld/Mods - nothing to copy."
  else
    mkdir -p "$TARGET"
    if command -v rsync >/dev/null; then
      rsync -a --delete --exclude obj --exclude bin --exclude .git --exclude rimworld_path.txt "$MOD_DIR/" "$TARGET/"
    else
      rm -rf "$TARGET" && mkdir -p "$TARGET" && (cd "$MOD_DIR" && tar cf - --exclude=./Source/obj --exclude=./Source/bin --exclude=./.git --exclude=./rimworld_path.txt .) | (cd "$TARGET" && tar xf -)
    fi
    echo "  Installed to: $TARGET"
  fi
fi
echo; echo "  Done. Enable 'Re:Zero - Authorities of the Witch' in the mod list (after Biotech)."
