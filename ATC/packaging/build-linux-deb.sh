#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
ATC_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="atc"
ARCH="amd64"
SRC_DIR="$ATC_DIR/build/linux"
BIN_FILE="$SRC_DIR/ATC-Linux.x86_64"
OUT_DIR="$ATC_DIR/build/installers"
OUT_DEB="$OUT_DIR/${PKG_NAME}_${VERSION}_${ARCH}.deb"

if [[ ! -f "$BIN_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh linux\n' "$BIN_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

mkdir -p \
    "$STAGE_DIR/DEBIAN" \
    "$STAGE_DIR/opt/ai-games/atc" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/atc/"
chmod 755 "$STAGE_DIR/opt/ai-games/atc/ATC-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/atc" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/atc/ATC-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/atc"

cp "$ATC_DIR/assets/atc-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/atc.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/atc.svg"

cat > "$STAGE_DIR/usr/share/applications/atc.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=ATC — Air Traffic Control
GenericName=Simulador de Control de Tráfico Aéreo
Comment=Radar táctico militar PPI con aeropuertos reales, rutas SID/STAR/IAP y cartillas EFB
Exec=/usr/bin/atc
Icon=atc
Terminal=false
Categories=Game;Simulation;
Keywords=ATC;radar;aviation;simulation;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/atc.desktop"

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
Description: ATC — Air Traffic Control (AI-Games Series v1.0.0)
 Simulador tactico 2D de control de trafico aereo con radar militar PPI,
 cinco aeropuertos reales (KSAN, MMMX, SKBO, LEMD, KJFK), rutas SID/STAR/IAP,
 cartillas vectoriales EFB, codigos de transpondedor y zonas de exclusion 3D.
 Solo simulacion; no apto para navegacion aerea real.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
