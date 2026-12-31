#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
F1_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="f1"
ARCH="amd64"
SRC_DIR="$F1_DIR/build/linux"
BIN_FILE="$SRC_DIR/F1-Linux.x86_64"
OUT_DIR="$F1_DIR/build/installers"
OUT_DEB="$OUT_DIR/${PKG_NAME}_${VERSION}_${ARCH}.deb"

if [[ ! -f "$BIN_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh linux\n' "$BIN_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

mkdir -p \
    "$STAGE_DIR/DEBIAN" \
    "$STAGE_DIR/opt/ai-games/f1" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/f1/"
chmod 755 "$STAGE_DIR/opt/ai-games/f1/F1-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/f1" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/f1/F1-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/f1"

cp "$F1_DIR/assets/f1-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/f1.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/f1.svg"

cat > "$STAGE_DIR/usr/share/applications/f1.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=F1 — Gran Premio Táctico
GenericName=Simulador Táctico de Carreras F1
Comment=24 circuitos reales, parrilla de 20 coches, estrategia ERS/DRS, neumáticos y boxes
Exec=/usr/bin/f1
Icon=f1
Terminal=false
Categories=Game;Simulation;Racing;
Keywords=F1;racing;motorsport;strategy;simulation;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/f1.desktop"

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
Description: F1 — Gran Premio Táctico (AI-Games Series v1.0.0)
 Simulador tactico 2D de Formula 1 con 24 circuitos reales del calendario,
 parrilla de 20 monoplazas, fisica Pacejka-lite, densidad del aire por altitud,
 gestion de ERS/DRS, cinco compuestos de neumaticos, clima dinamico y paradas en boxes.
 Solo simulacion ludica.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
