#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PONG_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="pong"
ARCH="amd64"
SRC_DIR="$PONG_DIR/build/linux"
BIN_FILE="$SRC_DIR/Pong-Linux.x86_64"
OUT_DIR="$PONG_DIR/build/installers"
OUT_DEB="$OUT_DIR/${PKG_NAME}_${VERSION}_${ARCH}.deb"

if [[ ! -f "$BIN_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh linux\n' "$BIN_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

mkdir -p \
    "$STAGE_DIR/DEBIAN" \
    "$STAGE_DIR/opt/ai-games/pong" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/pong/"
chmod 755 "$STAGE_DIR/opt/ai-games/pong/Pong-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/pong" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/pong/Pong-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/pong"

cp "$PONG_DIR/assets/pong-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/pong.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/pong.svg"

cat > "$STAGE_DIR/usr/share/applications/pong.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Pong — Duelo Arcade
GenericName=Juego Arcade de Pong
Comment=Pong arcade 120 Hz con efecto English, IA de 4 niveles, 2P local y 4 modificadores
Exec=/usr/bin/pong
Icon=pong
Terminal=false
Categories=Game;ArcadeGame;SportsGame;
Keywords=pong;arcade;duelo;retro;2p;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/pong.desktop"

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
Description: Pong — Duelo Arcade (AI-Games Series v1.0.0)
 Pong arcade 2D con simulacion fisica continua a 120 Hz, rebote angular
 continuo (+-60 grados), efecto English dinamico, 4 niveles de IA justa,
 modo 2 jugadores local, 4 modificadores arcade y accesibilidad completa.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
