#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
declare -a APP_LABELS=()
declare -a APP_KINDS=()
declare -a APP_PATHS=()
declare -a APP_DIRS=()

add_app() {
    APP_LABELS+=("$1")
    APP_KINDS+=("$2")
    APP_PATHS+=("$3")
    APP_DIRS+=("$4")
}

while IFS= read -r -d '' project_dir; do
    project_name="${project_dir##*/}"
    native_found=false

    while IFS= read -r -d '' candidate; do
        description="$(file --brief -- "$candidate")"
        if [[ "$description" == *ELF* && "$description" == *executable* ]]; then
            add_app "$project_name — ${candidate#"$project_dir"/}" "native" "$candidate" "$(dirname -- "$candidate")"
            native_found=true
        fi
    done < <(
        find "$project_dir" \
            \( -type d \( -name .git -o -name .godot -o -name node_modules -o -name .venv -o -name venv \) -prune \) -o \
            \( -type f -perm /111 -print0 \)
    )

    if [[ "$native_found" == true ]]; then
        continue
    fi

    if [[ -d "$project_dir/src" ]]; then
        while IFS= read -r -d '' candidate; do
            if grep -qE 'Gtk\.main[[:space:]]*\(' "$candidate"; then
                add_app "$project_name — Python/GTK" "python" "$candidate" "$project_dir"
            fi
        done < <(find "$project_dir/src" -maxdepth 1 -type f -name '*.py' -print0 | sort -z)
    fi

    package_file="$project_dir/package.json"
    electron_bin="$project_dir/node_modules/electron/dist/electron"
    if [[ -f "$package_file" && -x "$electron_bin" && -f "$project_dir/src/main.js" ]] &&
       node -e 'const p = JSON.parse(require("fs").readFileSync(process.argv[1], "utf8")); process.exit(p.scripts?.start ? 0 : 1)' "$package_file"; then
        add_app "$project_name — Electron" "electron" "$electron_bin" "$project_dir"
    fi
done < <(find "$ROOT_DIR" -mindepth 1 -maxdepth 1 -type d -print0 | sort -z)

# Priorizar AI-GAMES-HUB como primera opción si existe
for i in "${!APP_LABELS[@]}"; do
    if [[ "${APP_LABELS[$i]}" == AI-GAMES-HUB* && "$i" -gt 0 ]]; then
        lbl="${APP_LABELS[$i]}"; knd="${APP_KINDS[$i]}"; pth="${APP_PATHS[$i]}"; dr="${APP_DIRS[$i]}"
        unset 'APP_LABELS[$i]' 'APP_KINDS[$i]' 'APP_PATHS[$i]' 'APP_DIRS[$i]'
        APP_LABELS=("$lbl" "${APP_LABELS[@]}")
        APP_KINDS=("$knd" "${APP_KINDS[@]}")
        APP_PATHS=("$pth" "${APP_PATHS[@]}")
        APP_DIRS=("$dr" "${APP_DIRS[@]}")
        break
    fi
done

if ((${#APP_LABELS[@]} == 0)); then
    printf 'No se encontraron aplicaciones Linux en las subcarpetas de %s.\n' "$ROOT_DIR"
    exit 1
fi

printf 'Juegos disponibles:\n\n'
for index in "${!APP_LABELS[@]}"; do
    printf '  %d) %s\n' "$((index + 1))" "${APP_LABELS[$index]}"
done

printf '\nSelecciona el juego para iniciar (0 para salir): '
if ! IFS= read -r selection; then
    exit 0
fi

if [[ "$selection" == 0 ]]; then
    exit 0
fi

if [[ ! "$selection" =~ ^[0-9]+$ ]] || ((selection < 1 || selection > ${#APP_LABELS[@]})); then
    printf 'Selección inválida.\n' >&2
    exit 2
fi

index=$((selection - 1))
app_path="${APP_PATHS[$index]}"
app_dir="${APP_DIRS[$index]}"
printf 'Iniciando %s...\n' "${APP_LABELS[$index]}"
cd -- "$app_dir"

case "${APP_KINDS[$index]}" in
    native)
        exec "$app_path"
        ;;
    python)
        if ! command -v python3 >/dev/null 2>&1; then
            printf 'No se encontró Python 3, necesario para este juego.\n' >&2
            exit 1
        fi
        exec python3 -B "$app_path"
        ;;
    electron)
        exec "$app_path" "$app_dir"
        ;;
esac
