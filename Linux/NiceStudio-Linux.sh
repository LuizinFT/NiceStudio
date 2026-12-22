#!/usr/bin/env sh
set -eu
SCRIPT_DIR="$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)"
if [ ! -x "$SCRIPT_DIR/NiceStudio" ]; then
    printf '%s\n' "NiceStudio binary not found or not executable: $SCRIPT_DIR/NiceStudio" >&2
    printf '%s\n' "Extract the complete NiceStudio-Linux-x86_64 package and run: chmod +x NiceStudio NiceStudio-Linux.sh install-desktop.sh" >&2
    exit 1
fi
exec "$SCRIPT_DIR/NiceStudio" "$@"
