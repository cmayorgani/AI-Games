#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
PACMAN_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="pacman"
ARCH="amd64"
SRC_DIR="$PACMAN_DIR/build/linux"
BIN_FILE="$SRC_DIR/PacMan-Linux.x86_64"
OUT_DIR="$PACMAN_DIR/build/installers"
OUT_DEB="$OUT_DIR/${PKG_NAME}_${VERSION}_${ARCH}.deb"

if [[ ! -f "$BIN_FILE" ]]; then
    printf 'Error: no se encontro %s. Ejecuta primero ./scripts/build.sh linux\n' "$BIN_FILE" >&2
    exit 1
fi

STAGE_DIR="$(mktemp -d)"
trap 'rm -rf "$STAGE_DIR"' EXIT

mkdir -p \
    "$STAGE_DIR/DEBIAN" \
    "$STAGE_DIR/opt/ai-games/pacman" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/pacman/"
chmod 755 "$STAGE_DIR/opt/ai-games/pacman/PacMan-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/pacman-arcade" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/pacman/PacMan-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/pacman-arcade"

cp "$PACMAN_DIR/assets/pacman-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/pacman-arcade.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/pacman-arcade.svg"

cat > "$STAGE_DIR/usr/share/applications/pacman-arcade.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Pac-Man — Laberinto Arcade
GenericName=Juego Arcade de Laberinto
Comment=Clásico arcade 28x31 con IA auténtica de fantasmas (Blinky, Pinky, Inky, Clyde) y overlay en vivo
Exec=/usr/bin/pacman-arcade
Icon=pacman-arcade
Terminal=false
Categories=Game;ArcadeGame;
Keywords=pacman;arcade;laberinto;fantasmas;ia;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/pacman-arcade.desktop"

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
Description: Pac-Man — Laberinto Arcade (AI-Games Series v1.0.0)
 Juego arcade 2D construido en Godot 4.5 .NET con cuatro laberintos 28x31,
 inteligencia artificial autentica de 1980 (Blinky, Pinky, Inky y Clyde),
 overlay opcional de objetivos en vivo, tres paletas accesibles y audio procedural.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
