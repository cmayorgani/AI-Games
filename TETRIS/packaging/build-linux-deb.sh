#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="tetris"
ARCH="amd64"
SRC_DIR="$GAME_DIR/build/linux"
BIN_FILE="$SRC_DIR/Tetris-Linux.x86_64"
OUT_DIR="$GAME_DIR/build/installers"
OUT_DEB="$OUT_DIR/${PKG_NAME}_${VERSION}_${ARCH}.deb"

if [[ ! -f "$BIN_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh linux\n' "$BIN_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

mkdir -p \
    "$STAGE_DIR/DEBIAN" \
    "$STAGE_DIR/opt/ai-games/tetris" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/tetris/"
chmod 755 "$STAGE_DIR/opt/ai-games/tetris/Tetris-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/tetris" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/tetris/Tetris-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/tetris"

cp "$GAME_DIR/assets/tetris-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/tetris.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/tetris.svg"

cat > "$STAGE_DIR/usr/share/applications/tetris.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Tetris — Bloques Tácticos
GenericName=Puzzle de Bloques
Comment=Tetris con SRS wall-kicks, 7-Bag, Hold, Ghost, T-Spin, Maratón, Sprint 40L y Ultra 2 Min
Exec=/usr/bin/tetris
Icon=tetris
Terminal=false
Categories=Game;LogicGame;ArcadeGame;
Keywords=Tetris;puzzle;bloques;SRS;TSpin;maraton;sprint;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/tetris.desktop"

INSTALLED_SIZE="$(du -sk "$STAGE_DIR/opt" "$STAGE_DIR/usr" | awk '{s+=$1} END {print s}')"

cat > "$STAGE_DIR/DEBIAN/control" << EOF
Package: $PKG_NAME
Version: $VERSION
Section: games
Priority: optional
Architecture: $ARCH
Installed-Size: $INSTALLED_SIZE
Maintainer: Carlos Mayorga Hernández <https://github.com/cmayorgani>
Homepage: https://github.com/cmayorgani/AI-Games
Depends: libc6, libgl1, libx11-6, libxcursor1, libxinerama1, libxrandr2, libxi6, libasound2t64 | libasound2, libpulse0
Description: Tetris — Bloques Tácticos (AI-Games Series v1.0.0, GPL-3.0)
 Puzzle arcade determinista con SRS wall-kicks, 7-Bag, Hold, Ghost Piece,
 T-Spin, Back-to-Back, Combo, Perfect Clear, Maratón/Sprint/Ultra y zoom 100%-200%.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
