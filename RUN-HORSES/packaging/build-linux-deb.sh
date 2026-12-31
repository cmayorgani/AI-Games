#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="run-horse"
ARCH="amd64"
SRC_DIR="$GAME_DIR/build/linux"
BIN_FILE="$SRC_DIR/RunHorse-Linux.x86_64"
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
    "$STAGE_DIR/opt/ai-games/run-horse" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/run-horse/"
chmod 755 "$STAGE_DIR/opt/ai-games/run-horse/RunHorse-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/run-horse" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/run-horse/RunHorse-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/run-horse"

cp "$GAME_DIR/assets/run-horse-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/run-horse.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/run-horse.svg"

cat > "$STAGE_DIR/usr/share/applications/run-horse.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Run Horse — Hipódromo Táctico
GenericName=Carrera de Caballos Táctica y Sorteo Justo
Comment=Sorteo Justo CSPRNG, Grand Prix Táctico con resistencia/rebufo/sprint y repetición Foto-Finish 0.5x
Exec=/usr/bin/run-horse
Icon=run-horse
Terminal=false
Categories=Game;SportsGame;Simulation;
Keywords=horse;racing;hipodromo;sorteo;CSPRNG;simulation;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/run-horse.desktop"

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
Description: Run Horse — Hipódromo Táctico (AI-Games Series v1.0.0)
 Juego nativo de carreras de caballos en Godot 4.5 .NET con dos modos:
 Sorteo Justo 100% equiprobable mediante CSPRNG Fisher-Yates y Grand Prix
 Tactico con resistencia, estilos de ritmo, rebufo, agotamiento y sprint.
 Incluye torneos Copa 3/5, multijugador local (1-6) y Foto-Finish 0.5x.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
