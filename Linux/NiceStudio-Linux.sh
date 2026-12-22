#!/usr/bin/env sh
SCRIPT_DIR="$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)"
if [ -x "$SCRIPT_DIR/NiceStudio" ]; then
    exec "$SCRIPT_DIR/NiceStudio" "$@"
fi
exec python3 "$SCRIPT_DIR/nicestudio_vinegar.py" "$@"
