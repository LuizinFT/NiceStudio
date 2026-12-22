#!/usr/bin/env sh
set -eu

SCRIPT_DIR="$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)"
DATA_HOME="${XDG_DATA_HOME:-${HOME:?HOME is not set}/.local/share}"
APPLICATIONS_DIR="$DATA_HOME/applications"
DESKTOP_FILE="$APPLICATIONS_DIR/nicestudio.desktop"

mkdir -p "$APPLICATIONS_DIR"

python3 - "$SCRIPT_DIR" "$DESKTOP_FILE" <<'PY'
from pathlib import Path
import os
import sys
import tempfile

app_dir = Path(sys.argv[1]).resolve()
desktop_file = Path(sys.argv[2])
executable = app_dir / "NiceStudio"
if not executable.is_file():
    raise SystemExit(f"NiceStudio binary not found: {executable}")
if not os.access(executable, os.X_OK):
    raise SystemExit(
        f"NiceStudio is not executable: {executable}\n"
        "Run: chmod +x NiceStudio NiceStudio-Linux.sh install-desktop.sh"
    )

# Desktop Entry Exec uses its own quoting rules. Quote the absolute executable
# path so extracted folders containing spaces still launch as one argument.
exec_path = str(executable).replace("\\", "\\\\").replace('"', '\\"').replace("%", "%%")
working_dir = str(app_dir)
contents = "\n".join((
    "[Desktop Entry]",
    "Version=1.0",
    "Type=Application",
    "Name=NiceStudio",
    "Comment=Configurar temas e fontes do Roblox Studio pelo Vinegar",
    'Exec="' + exec_path + '"',
    "Path=" + working_dir,
    "Icon=applications-development",
    "Terminal=false",
    "Categories=Utility;",
    "StartupNotify=true",
    "",
))

desktop_file.parent.mkdir(parents=True, exist_ok=True)
fd, temporary = tempfile.mkstemp(prefix=".nicestudio-", dir=desktop_file.parent)
try:
    with os.fdopen(fd, "w", encoding="utf-8", newline="\n") as stream:
        stream.write(contents)
    os.chmod(temporary, 0o644)
    os.replace(temporary, desktop_file)
except Exception:
    try:
        os.unlink(temporary)
    except OSError:
        pass
    raise

print(f"Atalho do NiceStudio instalado: {desktop_file}")
PY
