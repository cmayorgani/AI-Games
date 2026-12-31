#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="asteroides"
ARCH="amd64"
SRC_DIR="$GAME_DIR/build/linux"
BIN_FILE="$SRC_DIR/Asteroides-Linux.x86_64"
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
    "$STAGE_DIR/opt/ai-games/asteroides" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/asteroides/"
chmod 755 "$STAGE_DIR/opt/ai-games/asteroides/Asteroides-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/asteroides" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/asteroides/Asteroides-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/asteroides"

cp "$GAME_DIR/assets/asteroides-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/asteroides.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/asteroides.svg"

cat > "$STAGE_DIR/usr/share/applications/asteroides.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=ASTEROIDES — Gravedad Cero
GenericName=Arcade Espacial 0G
Comment=Combate espacial newtoniano en gravedad cero real con fragmentacion y reacciones en cadena
Exec=/usr/bin/asteroides
Icon=asteroides
Terminal=false
Categories=Game;ArcadeGame;
Keywords=asteroides;espacio;0G;gravedad cero;arcade;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/asteroides.desktop"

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
Description: ASTEROIDES — Gravedad Cero (AI-Games Series v1.0.0)
 Arcade espacial vectorial con fisica newtoniana de gravedad cero real (0G),
 espacio toroidal 1920x1080, fragmentacion con conservacion de momento lineal,
 asteroides metalicos, helados y volatiles con reacciones en cadena y audio procedural.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
