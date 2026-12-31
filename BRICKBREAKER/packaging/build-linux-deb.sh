#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="brickbreaker"
ARCH="amd64"
SRC_DIR="$GAME_DIR/build/linux"
BIN_FILE="$SRC_DIR/BrickBreaker-Linux.x86_64"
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
    "$STAGE_DIR/opt/ai-games/brickbreaker" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/brickbreaker/"
chmod 755 "$STAGE_DIR/opt/ai-games/brickbreaker/BrickBreaker-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/brickbreaker" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/brickbreaker/BrickBreaker-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/brickbreaker"

cp "$GAME_DIR/assets/brickbreaker-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/brickbreaker.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/brickbreaker.svg"

cat > "$STAGE_DIR/usr/share/applications/brickbreaker.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=BrickBreaker — Muro Arcade
GenericName=Arcade Rompeladrillos
Comment=20 niveles arcade con fisica de rebote por zonas, 5 tipos de ladrillo, 7 capsulas y accesibilidad
Exec=/usr/bin/brickbreaker
Icon=brickbreaker
Terminal=false
Categories=Game;ArcadeGame;
Keywords=BrickBreaker;breakout;arkanoid;arcade;retro;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/brickbreaker.desktop"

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
Description: BrickBreaker — Muro Arcade (AI-Games Series v1.0.0)
 Rompeladrillos arcade determinista a 120 Hz con 20 niveles (fortalezas en 10 y 20),
 5 tipos de ladrillo, 7 capsulas funcionales, audio procedural y accesibilidad.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
