#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
APP_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="robots-wars"
ARCH="amd64"
SRC_DIR="$APP_DIR/build/linux"
BIN_FILE="$SRC_DIR/RobotsWars-Linux.x86_64"
OUT_DIR="$APP_DIR/build/installers"
OUT_DEB="$OUT_DIR/${PKG_NAME}_${VERSION}_${ARCH}.deb"

if [[ ! -f "$BIN_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh linux\n' "$BIN_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

mkdir -p \
    "$STAGE_DIR/DEBIAN" \
    "$STAGE_DIR/opt/ai-games/robots-wars" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/robots-wars/"
chmod 755 "$STAGE_DIR/opt/ai-games/robots-wars/RobotsWars-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/robots-wars" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/robots-wars/RobotsWars-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/robots-wars"

cp "$APP_DIR/assets/robots-wars-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/robots-wars.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/robots-wars.svg"

cat > "$STAGE_DIR/usr/share/applications/robots-wars.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=ROBOTS-WARS — Arena Táctica
GenericName=Arena Táctica de Combate Robótico
Comment=Arena 25x17 con 5 clases hostiles, barreras destructibles, línea de visión real y jefes cada 5 salas
Exec=/usr/bin/robots-wars
Icon=robots-wars
Terminal=false
Categories=Game;ActionGame;
Keywords=robots;arcade;tactical;shooter;arena;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/robots-wars.desktop"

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
Description: ROBOTS-WARS — Arena Táctica (AI-Games Series v1.0.0)
 Juego tactico cenital de combate entre mechs en salas 25x17 con 4 salidas anchas,
 barreras destructibles, 5 clases enemigas, francotirador con laser de aviso de 1.2s,
 drenaje de calor, escudo recargable, dash tactico y jefe de sector cada 5 salas.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
