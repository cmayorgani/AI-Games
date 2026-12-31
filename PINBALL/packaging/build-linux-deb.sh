#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PINBALL_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="pinball"
ARCH="amd64"
SRC_DIR="$PINBALL_DIR/build/linux"
BIN_FILE="$SRC_DIR/Pinball-Linux.x86_64"
OUT_DIR="$PINBALL_DIR/build/installers"
OUT_DEB="$OUT_DIR/${PKG_NAME}_${VERSION}_${ARCH}.deb"

if [[ ! -f "$BIN_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh linux\n' "$BIN_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

mkdir -p \
    "$STAGE_DIR/DEBIAN" \
    "$STAGE_DIR/opt/ai-games/pinball" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/pinball/"
chmod 755 "$STAGE_DIR/opt/ai-games/pinball/Pinball-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/pinball" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/pinball/Pinball-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/pinball"

cp "$PINBALL_DIR/assets/pinball-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/pinball.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/pinball.svg"

cat > "$STAGE_DIR/usr/share/applications/pinball.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Pinball — Mesa Arcade
GenericName=Juego Arcade de Pinball
Comment=Pinball arcade con fisica 240 Hz, multibola, 3 mesas, panel DMD y accesibilidad
Exec=/usr/bin/pinball
Icon=pinball
Terminal=false
Categories=Game;ArcadeGame;
Keywords=pinball;arcade;flipper;multiball;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/pinball.desktop"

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
Description: Pinball — Mesa Arcade (AI-Games Series v1.0.0)
 Pinball arcade 2D con simulacion fisica determinista a 240 Hz,
 tres mesas (Neon Arcade 1985, Estacion Espacial P31 y Alto Contraste),
 flippers con velocidad angular real, pop bumpers, slingshots, blancos
 abatibles, carriles A-I-G, multibola, Ball Save y panel DMD.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
