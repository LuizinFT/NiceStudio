#!/usr/bin/env sh
set -eu

SCRIPT_DIR="$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)"
DATA_HOME="\${XDG_DATA_HOME:-\${HOME:?HOME is not set}/.local/share}"
APPLICATIONS_DIR="$DATA_HOME/applications"
DESKTOP_FILE="$APPLICATIONS_DIR/nicestudio.desktop"
EXECUTABLE="$SCRIPT_DIR/NiceStudio"

if [ ! -f "$EXECUTABLE" ]; then
    printf '%s\n' "NiceStudio binary not found: $EXECUTABLE" >&2
    exit 1
fi
if [ ! -x "$EXECUTABLE" ]; then
    printf '%s\n' "NiceStudio is not executable. Run: chmod +x NiceStudio install-desktop.sh" >&2
    exit 1
fi

# Escape Desktop Entry Exec syntax without depending on Python or another runtime.
escape_exec() {
    printf '%s' "$1" | sed 's/%/%%/g; s/\\/\\\\/g; s/"/\\"/g'
}

EXEC_PATH="$(escape_exec "$EXECUTABLE")"
mkdir -p "$APPLICATIONS_DIR"
TEMP_FILE="$APPLICATIONS_DIR/.nicestudio.desktop.$$"
trap 'rm -f "$TEMP_FILE"' EXIT HUP INT TERM
umask 022

cat > "$TEMP_FILE" <<EOF
[Desktop Entry]
Version=1.0
Type=Application
Name=NiceStudio
Comment=Configurar temas e fontes do Roblox Studio pelo Vinegar
Exec="$EXEC_PATH"
Icon=applications-development
Terminal=false
Categories=Utility;Development;
StartupNotify=true
EOF

chmod 0644 "$TEMP_FILE"
mv -f "$TEMP_FILE" "$DESKTOP_FILE"
trap - EXIT HUP INT TERM
printf 'Atalho do NiceStudio instalado: %s\n' "$DESKTOP_FILE"
