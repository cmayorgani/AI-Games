#!/usr/bin/env bash
set -euo pipefail
SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
OUT_DIR="$GAME_DIR/build/installers"
OUT_DEB="$OUT_DIR/ai-games-hub_${VERSION}_amd64.deb"
STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT
mkdir -p "$STAGE_DIR/DEBIAN" "$STAGE_DIR/opt/ai-games/ai-games-hub" "$STAGE_DIR/usr/bin" "$STAGE_DIR/usr/share/applications" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" "$OUT_DIR"
cp -a "$GAME_DIR/build/linux/." "$STAGE_DIR/opt/ai-games/ai-games-hub/"
chmod 755 "$STAGE_DIR/opt/ai-games/ai-games-hub/AiGamesHub-Linux.x86_64"
printf '#!/usr/bin/env bash\nexec /opt/ai-games/ai-games-hub/AiGamesHub-Linux.x86_64 "$@"\n' > "$STAGE_DIR/usr/bin/ai-games-hub"
chmod 755 "$STAGE_DIR/usr/bin/ai-games-hub"
cp "$GAME_DIR/assets/hub-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/ai-games-hub.svg"
cat > "$STAGE_DIR/usr/share/applications/ai-games-hub.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=AI-Games Hub — Lanzador
Comment=Lanzador gráfico de la colección AI-Games (16 juegos)
Exec=/usr/bin/ai-games-hub
Icon=ai-games-hub
Terminal=false
Categories=Game;
EOF
INSTALLED_SIZE="$(du -sk "$STAGE_DIR/opt" "$STAGE_DIR/usr" | awk '{s+=$1} END {print s}')"
cat > "$STAGE_DIR/DEBIAN/control" << EOF
Package: ai-games-hub
Version: $VERSION
Section: games
Priority: optional
Architecture: amd64
Installed-Size: $INSTALLED_SIZE
Maintainer: Carlos Mayorga Hernández <https://github.com/cmayorgani>
Homepage: https://github.com/cmayorgani/AI-Games
Depends: libc6, libgl1, libx11-6, libxcursor1, libxinerama1, libxrandr2, libxi6
Description: AI-Games Hub — Lanzador gráfico para los 16 juegos AI-Games (GPL-3.0)
EOF
dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
