#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="submarine"
ARCH="amd64"
SRC_DIR="$GAME_DIR/build/linux"
BIN_FILE="$SRC_DIR/Submarine-Linux.x86_64"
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
    "$STAGE_DIR/opt/ai-games/submarine" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/submarine/"
chmod 755 "$STAGE_DIR/opt/ai-games/submarine/Submarine-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/submarine" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/submarine/Submarine-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/submarine"

cp "$GAME_DIR/assets/submarine-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/submarine.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/submarine.svg"

cat > "$STAGE_DIR/usr/share/applications/submarine.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Submarine — Silencio en las Profundidades
GenericName=Simulador Submarino
Comment=Simulador táctico con acústica real, termoclina, TMA, periscopio, torpedos filoguiados y consola de puente
Exec=/usr/bin/submarine
Icon=submarine
Terminal=false
Categories=Game;Simulation;StrategyGame;
Keywords=Submarine;submarino;sonar;TMA;torpedo;simulador;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/submarine.desktop"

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
Description: Submarine — Silencio en las Profundidades (AI-Games Series v1.0.0, GPL-3.0)
 Simulador táctico 2D de submarinos con 4 clases (WWII y Moderno), 5 teatros reales,
 acústica y termoclina, TMA, cascada de sonar, periscopio y consola de comandos por texto.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
