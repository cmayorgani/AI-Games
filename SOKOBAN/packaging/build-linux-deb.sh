#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="sokoban"
ARCH="amd64"
SRC_DIR="$PROJECT_DIR/build/linux"
BIN_FILE="$SRC_DIR/Sokoban-Linux.x86_64"
OUT_DIR="$PROJECT_DIR/build/installers"
OUT_DEB="$OUT_DIR/${PKG_NAME}_${VERSION}_${ARCH}.deb"

if [[ ! -f "$BIN_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh linux\n' "$BIN_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

mkdir -p \
    "$STAGE_DIR/DEBIAN" \
    "$STAGE_DIR/opt/ai-games/$PKG_NAME" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/$PKG_NAME/"
chmod 755 "$STAGE_DIR/opt/ai-games/$PKG_NAME/Sokoban-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/$PKG_NAME" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/sokoban/Sokoban-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/$PKG_NAME"

cp "$PROJECT_DIR/assets/sokoban-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/$PKG_NAME.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/$PKG_NAME.svg"

cat > "$STAGE_DIR/usr/share/applications/$PKG_NAME.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Sokoban — Maestro del Almacén
GenericName=Juego de Acertijos y Lógica
Comment=100 niveles verificados con Click-to-Move, detección de bloqueos (deadlock) y accesibilidad
Exec=/usr/bin/$PKG_NAME
Icon=$PKG_NAME
Terminal=false
Categories=Game;LogicGame;
Keywords=Sokoban;puzzle;logic;warehouse;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/$PKG_NAME.desktop"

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
Description: Sokoban — Maestro del Almacén (AI-Games Series v1.0.0)
 Juego de logica con 100 niveles verificados en 4 capitulos, deteccion
 de deadlocks estaticos y dinamicos, Undo/Redo ilimitado, Click-to-Move BFS,
 zoom global 100%-200% y tres paletas de alto contraste.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
