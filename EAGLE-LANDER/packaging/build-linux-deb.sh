#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="eagle-lander"
ARCH="amd64"
SRC_DIR="$PROJECT_DIR/build/linux"
BIN_FILE="$SRC_DIR/EagleLander-Linux.x86_64"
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
    "$STAGE_DIR/opt/ai-games/eagle-lander" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/eagle-lander/"
chmod 755 "$STAGE_DIR/opt/ai-games/eagle-lander/EagleLander-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/eagle-lander" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/eagle-lander/EagleLander-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/eagle-lander"

cp "$PROJECT_DIR/assets/eagle-lander-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/eagle-lander.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/eagle-lander.svg"

cat > "$STAGE_DIR/usr/share/applications/eagle-lander.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Eagle Lander — Descenso Lunar
GenericName=Simulador de Aterrizaje Lunar y Planetario
Comment=Simulador 2D con 5 astros reales, control Clásico y Apollo, consola DSKY y física determinista
Exec=/usr/bin/eagle-lander
Icon=eagle-lander
Terminal=false
Categories=Game;Simulation;
Keywords=lander;moon;apollo;space;simulation;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/eagle-lander.desktop"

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
Description: Eagle Lander — Descenso Lunar (AI-Games Series v1.0.0)
 Simulador 2D de descenso lunar y planetario con 5 astros reales (Luna, Europa,
 Marte, Titán y Tierra), modos Clásico Asistido y Simulación Apollo, telemetría
 DSKY, alarmas 1201/1202, arco balístico predictivo y audio procedural.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
