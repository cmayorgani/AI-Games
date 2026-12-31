#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="$(cd -- "$SCRIPT_DIR/.." && pwd)"
VERSION="1.0.0"
PKG_NAME="centipede"
ARCH="amd64"
SRC_DIR="$GAME_DIR/build/linux"
BIN_FILE="$SRC_DIR/Centipede-Linux.x86_64"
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
    "$STAGE_DIR/opt/ai-games/centipede" \
    "$STAGE_DIR/usr/bin" \
    "$STAGE_DIR/usr/share/applications" \
    "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps" \
    "$OUT_DIR"

cp -a "$SRC_DIR/." "$STAGE_DIR/opt/ai-games/centipede/"
chmod 755 "$STAGE_DIR/opt/ai-games/centipede/Centipede-Linux.x86_64"

cat > "$STAGE_DIR/usr/bin/centipede" << 'EOF'
#!/usr/bin/env bash
exec /opt/ai-games/centipede/Centipede-Linux.x86_64 "$@"
EOF
chmod 755 "$STAGE_DIR/usr/bin/centipede"

cp "$GAME_DIR/assets/centipede-icon.svg" "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/centipede.svg"
chmod 644 "$STAGE_DIR/usr/share/icons/hicolor/scalable/apps/centipede.svg"

cat > "$STAGE_DIR/usr/share/applications/centipede.desktop" << EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=Centipede — Jardín Táctico
GenericName=Arcade Táctico
Comment=Ciempiés clásico en grilla 28×30 con IA de división, hongos venenosos, araña, pulga y escorpión
Exec=/usr/bin/centipede
Icon=centipede
Terminal=false
Categories=Game;ArcadeGame;
Keywords=Centipede;arcade;retro;garden;
EOF
chmod 644 "$STAGE_DIR/usr/share/applications/centipede.desktop"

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
Description: Centipede — Jardín Táctico (AI-Games Series v1.0.0)
 Arcade tactico 2D en grilla 28x30 con hongos destructibles y envenenados,
 IA autentica de division del ciempies, arana (300/600/900), pulga y escorpion,
 audio procedural y accesibilidad para baja vision.
EOF

dpkg-deb --root-owner-group --build "$STAGE_DIR" "$OUT_DEB"
printf 'Instalador Linux generado: %s\n' "$OUT_DEB"
