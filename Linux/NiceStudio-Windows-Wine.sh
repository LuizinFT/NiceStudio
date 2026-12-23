#!/usr/bin/env sh
set -eu

SCRIPT_DIR="$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)"
PACKAGE_DIR="$SCRIPT_DIR"
if [ ! -f "$PACKAGE_DIR/Windows/NiceStudio.exe" ] && [ -f "$SCRIPT_DIR/../Windows/NiceStudio.exe" ]; then
    PACKAGE_DIR="$(CDPATH= cd -- "$SCRIPT_DIR/.." && pwd)"
fi
WINDOWS_DIR="$PACKAGE_DIR/Windows"
WINDOWS_EXE="$WINDOWS_DIR/NiceStudio.exe"
MODS_DIR="$PACKAGE_DIR/Mods"

if [ ! -f "$WINDOWS_EXE" ]; then
    printf '%s\n' "Executável Windows não encontrado: $WINDOWS_EXE" >&2
    printf '%s\n' "Extraia o pacote Linux completo, incluindo a pasta Windows/." >&2
    exit 2
fi

if command -v wine >/dev/null 2>&1; then
    WINE_BIN="$(command -v wine)"
elif command -v wine64 >/dev/null 2>&1; then
    WINE_BIN="$(command -v wine64)"
else
    printf '%s\n' "Wine não encontrado. Instale o Wine na sua distribuição Linux e tente novamente." >&2
    exit 127
fi

WINE_PREFIX="${NICESTUDIO_WINEPREFIX:-${VINEGAR_WINEPREFIX:-${WINEPREFIX:-}}}"
if [ -z "$WINE_PREFIX" ]; then
    for candidate in \
        "$HOME/.var/app/org.vinegarhq.Vinegar/data/vinegar/prefixes/studio" \
        "${XDG_DATA_HOME:-$HOME/.local/share}/vinegar/prefixes/studio" \
        "$HOME/.local/share/vinegar/prefixes/studio"; do
        if [ -d "$candidate/drive_c" ]; then
            WINE_PREFIX="$candidate"
            break
        fi
    done
fi
if [ -z "$WINE_PREFIX" ]; then
    WINE_PREFIX="$HOME/.wine"
fi
if [ ! -d "$WINE_PREFIX/drive_c" ]; then
    printf '%s\n' "Prefixo Wine inválido ou inexistente: $WINE_PREFIX" >&2
    printf '%s\n' "Defina NICESTUDIO_WINEPREFIX com o caminho do prefixo usado pelo Vinegar." >&2
    exit 2
fi

export WINEPREFIX="$WINE_PREFIX"
export WINEDEBUG="${WINEDEBUG:--all}"

# Seed the bundled mods into the Wine user's Downloads folder only when the
# destination does not exist. Existing user mods are never replaced.
if [ -d "$MODS_DIR" ]; then
    USERS_DIR="$WINEPREFIX/drive_c/users"
    WINE_PROFILE=""
    if [ -n "${NICESTUDIO_WINE_USER:-}" ] && [ -d "$USERS_DIR/$NICESTUDIO_WINE_USER" ]; then
        WINE_PROFILE="$USERS_DIR/$NICESTUDIO_WINE_USER"
    else
        for profile in "$USERS_DIR"/*; do
            [ -d "$profile" ] || continue
            profile_name="$(basename "$profile")"
            case "$profile_name" in
                Public|"Default"|"Default User"|"All Users") continue ;;
            esac
            if [ -d "$profile/AppData/Local/Roblox" ]; then
                WINE_PROFILE="$profile"
                break
            fi
            if [ -z "$WINE_PROFILE" ] && [ -d "$profile/AppData" ]; then
                WINE_PROFILE="$profile"
            fi
        done
    fi

    if [ -n "$WINE_PROFILE" ]; then
        MODS_PARENT="$WINE_PROFILE/Downloads/NiceStudio"
        MODS_DEST="$MODS_PARENT/Mods"
        mkdir -p "$MODS_PARENT"
        if [ ! -e "$MODS_DEST" ] && [ ! -L "$MODS_DEST" ]; then
            cp -R "$MODS_DIR" "$MODS_PARENT/"
            printf '%s\n' "Mods do pacote copiados para o perfil Wine: $MODS_DEST"
        else
            printf '%s\n' "Pasta Mods existente preservada: $MODS_DEST"
        fi
    else
        printf '%s\n' "Aviso: não foi possível identificar o perfil do usuário Wine; confira Downloads/NiceStudio/Mods." >&2
    fi
fi

printf '%s\n' "Abrindo o NiceStudio Windows pelo Wine."
printf '%s\n' "Prefixo: $WINEPREFIX"
printf '%s\n' "Compatibilidade WinForms/.NET depende do Wine Mono ou .NET instalado nesse prefixo."

cd "$WINDOWS_DIR"
exec "$WINE_BIN" "$WINDOWS_EXE" "$@"
