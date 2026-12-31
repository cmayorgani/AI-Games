#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="paratrooper"
ARCH="amd64"
SRC_DIR="$GAME_DIR/build/linux"
BIN_FILE="$SRC_DIR/Paratrooper-Linux.x86_64"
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
    "$STAGE_DIR/opt/ai-games/paratrooper" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/paratrooper/"
chmod 755 "$STAGE_DIR/opt/ai-games/paratrooper/Paratrooper-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/paratrooper" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/paratrooper/Paratrooper-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/paratrooper"

cp "$GAME_DIR/assets/paratrooper-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/paratrooper.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/paratrooper.svg"

cat > "$STAGE_DIR/usr/share/applications/paratrooper.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Paratrooper — Defensa Antiaérea
GenericName=Arcade Defensa Antiaérea
Comment=Defiende la torreta fija en modo Clásico 1982 o Táctico Moderno con pirámide de 4, cazas y power-ups
Exec=/usr/bin/paratrooper
Icon=paratrooper
Terminal=false
Categories=Game;ArcadeGame;
Keywords=Paratrooper;arcade;retro;1982;torreta;antiaereo;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/paratrooper.desktop"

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
Description: Paratrooper — Defensa Antiaérea (AI-Games Series v1.0.0, GPL-3.0)
 Arcade determinista a 120 Hz con modo Clásico 1982 y Táctico Moderno, corte
 de paracaídas, pirámide de 4 paracaidistas, cazas bombarderos, power-ups y zoom 100%-200%.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
