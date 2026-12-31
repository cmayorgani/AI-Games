#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
OUT_DIR="$GAME_DIR/build/installers"
OUT_DEB="$OUT_DIR/carrier-ops_${VERSION}_amd64.deb"
STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT
mkdir -p "$STAGE_DIR/DEBIAN" "$STAGE_DIR/opt/ai-games/carrier-ops" "$STAGE_DIR/usr/bin" "$STAGE_DIR/usr/share/applications" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" "$OUT_DIR"
cp -a "$GAME_DIR/build/linux/." "$STAGE_DIR/opt/ai-games/carrier-ops/"
chmod 755 "$STAGE_DIR/opt/ai-games/carrier-ops/CarrierOps-Linux.x86_64"
printf '#!/usr/bin/env bash\nexec /opt/ai-games/carrier-ops/CarrierOps-Linux.x86_64 "$@"\n' > "$STAGE_DIR/usr/bin/carrier-ops"
chmod 755 "$STAGE_DIR/usr/bin/carrier-ops"
cp "$GAME_DIR/assets/carrier-ops-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/carrier-ops.svg"
cat > "$STAGE_DIR/usr/share/applications/carrier-ops.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Carrier Ops — Simulador de Portaaviones
Comment=Pri-Fly, Cubierta de vuelo, Radar CATCC, LSO La Bola y CIC Grupo de Combate
Exec=/usr/bin/carrier-ops
Icon=carrier-ops
Terminal=false
Categories=Game;Simulation;StrategyGame;
EOF
INSTALLED_SIZE="$(du -sk "$STAGE_DIR/opt" "$STAGE_DIR/usr" | awk '{s+=$1} END {print s}')"
cat > "$STAGE_DIR/DEBIAN/control" << EOF
Package: carrier-ops
Version: $VERSION
Section: games
Priority: optional
Architecture: amd64
Installed-Size: $INSTALLED_SIZE
Maintainer: Carlos Mayorga Hernández <https://github.com/cmayorgani>
Homepage: https://github.com/cmayorgani/AI-Games
Depends: libc6, libgl1, libx11-6, libxcursor1, libxinerama1, libxrandr2, libxi6, libasound2t64 | libasound2, libpulse0
Description: Carrier Ops — Simulador de Portaaviones (AI-Games Series v1.0.0, GPL-3.0)
EOF
dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
