#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
OUT_DIR="$GAME_DIR/build/installers"
OUT_DEB="$OUT_DIR/scorched-tanks_${VERSION}_amd64.deb"
STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT
mkdir -p "$STAGE_DIR/DEBIAN" "$STAGE_DIR/opt/ai-games/scorched-tanks" "$STAGE_DIR/usr/bin" "$STAGE_DIR/usr/share/applications" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" "$OUT_DIR"
cp -a "$GAME_DIR/build/linux/." "$STAGE_DIR/opt/ai-games/scorched-tanks/"
chmod 755 "$STAGE_DIR/opt/ai-games/scorched-tanks/ScorchedTanks-Linux.x86_64"
printf '#!/usr/bin/env bash\nexec /opt/ai-games/scorched-tanks/ScorchedTanks-Linux.x86_64 "$@"\n' > "$STAGE_DIR/usr/bin/scorched-tanks"
chmod 755 "$STAGE_DIR/usr/bin/scorched-tanks"
cp "$GAME_DIR/assets/scorched-tanks-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/scorched-tanks.svg"
cat > "$STAGE_DIR/usr/share/applications/scorched-tanks.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Scorched Tanks — Artillería Balística
Comment=Artillería balística por turnos con terreno destructible, 8 biomas, 12 armas y tienda
Exec=/usr/bin/scorched-tanks
Icon=scorched-tanks
Terminal=false
Categories=Game;StrategyGame;ArcadeGame;
EOF
INSTALLED_SIZE="$(du -sk "$STAGE_DIR/opt" "$STAGE_DIR/usr" | awk '{s+=$1} END {print s}')"
cat > "$STAGE_DIR/DEBIAN/control" << EOF
Package: scorched-tanks
Version: $VERSION
Section: games
Priority: optional
Architecture: amd64
Installed-Size: $INSTALLED_SIZE
Maintainer: Carlos Mayorga Hernández <https://github.com/cmayorgani>
Homepage: https://github.com/cmayorgani/AI-Games
Depends: libc6, libgl1, libx11-6, libxcursor1, libxinerama1, libxrandr2, libxi6, libasound2t64 | libasound2, libpulse0
Description: Scorched Tanks — Artillería Balística (AI-Games Series #21 v1.0.0, GPL-3.0)
EOF
dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
