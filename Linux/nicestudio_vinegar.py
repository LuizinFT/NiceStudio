#!/usr/bin/env python3
"""NiceStudio companion for Roblox Studio installed through Vinegar on Linux.

This tool applies exported Foundation theme JSON files (including the script editor
colors) to Vinegar's Wine prefix, can replace the Studio font files with a chosen
.ttf/.otf font (backed up for restoration), caps Roblox Studio CPU usage (20% by
default) with SIGSTOP/SIGCONT duty cycling, and launches every Roblox Studio window.
It does not modify Roblox's built-in plugin bundles or disable their integrity checks.
Standard library only; Tkinter is optional for the graphical interface.
"""
from __future__ import annotations

import argparse
import atexit
import hashlib
import json
import os
import re
import shlex
import shutil
import signal
import stat
import struct
import subprocess
import sys
import tempfile
import threading
import time
import zipfile
from pathlib import Path
from typing import Optional

APP_ID = "org.vinegarhq.Vinegar"
ORIGINAL_MARKER = b":/Platform"
PATCHED_MARKER = b"C:/Platfor"
THEME_FILES = ("FoundationDarkTheme.json", "FoundationLightTheme.json")
PACKAGE_FORMAT = "NiceStudioVinegarPackage/1"
CPU_LIMIT_DEFAULT = 20.0
FONT_TARGET_PREFIXES = ("BuilderSans-", "BuilderMono-", "BuilderExtended-", "FiraMono-")
FONT_EXTENSIONS = (".otf", ".ttf")
Q_FONT_RE = re.compile(r'(<QFont\s+name="[^"]+">)([^<]*)(</QFont>)', re.IGNORECASE)

# open stderr sinks for processes that keep running after launch_studio() returns
_OPEN_LOG_FILES: list[tuple[object, str]] = []


def _close_open_logs() -> None:
    for handle, name in list(_OPEN_LOG_FILES):
        try:
            handle.close()
        except Exception:
            pass
        try:
            os.unlink(name)
        except OSError:
            pass
    _OPEN_LOG_FILES.clear()


atexit.register(_close_open_logs)


class NiceStudioError(RuntimeError):
    pass


# --------------------------------------------------------------------------- config


def _xdg_dir(variable: str, fallback: Path) -> Path:
    """Return an absolute XDG directory, ignoring unset/empty/relative overrides."""
    value = os.environ.get(variable, "")
    if value.strip():
        candidate = Path(value).expanduser()
        if candidate.is_absolute():
            return candidate
    return Path(fallback).expanduser()


def config_path() -> Path:
    return _xdg_dir("XDG_CONFIG_HOME", Path.home() / ".config") / "nicestudio-vinegar" / "config.json"


def load_config() -> dict:
    try:
        data = json.loads(config_path().read_text(encoding="utf-8"))
        return data if isinstance(data, dict) else {}
    except Exception:
        return {}


def save_config(updates: dict) -> None:
    cfg = load_config()
    for key, value in updates.items():
        if value is None or (isinstance(value, str) and not value.strip()):
            cfg.pop(key, None)
        else:
            cfg[key] = value
    path = config_path()
    path.parent.mkdir(parents=True, exist_ok=True)
    atomic_write(path, json.dumps(cfg, indent=2, ensure_ascii=False).encode("utf-8"))


def parse_limit(value, default: float = CPU_LIMIT_DEFAULT) -> float:
    try:
        number = float(str(value).replace(",", "."))
    except (TypeError, ValueError):
        number = default
    if number != number:  # NaN
        number = default
    return max(1.0, min(100.0, number))


# --------------------------------------------------------------------------- Vinegar discovery


def data_roots() -> list[Path]:
    roots: list[Path] = []
    home = Path.home()
    roots.extend([
        home / ".var" / "app" / APP_ID / "data" / "vinegar",
        _xdg_dir("XDG_DATA_HOME", home / ".local" / "share") / "vinegar",
        home / ".local" / "share" / "vinegar",
    ])
    out: list[Path] = []
    for path in roots:
        if path not in out and path.exists():
            out.append(path)
    return out


def detect_prefix() -> Optional[Path]:
    for root in data_roots():
        candidate = root / "prefixes" / "studio"
        if (candidate / "drive_c").is_dir():
            return candidate.resolve()
    return None


def _which_all(names: tuple[str, ...]) -> list[str]:
    found: list[str] = []
    for name in names:
        located = shutil.which(name)
        if located and located not in found:
            found.append(located)
    home = Path.home()
    for relative in (".local/bin", "bin", ".cargo/bin", "Applications"):
        folder = home / relative
        if not folder.is_dir():
            continue
        for name in names:
            candidate = folder / name
            if candidate.is_file() and os.access(str(candidate), os.X_OK):
                text = str(candidate)
                if text not in found:
                    found.append(text)
    return found


def flatpak_vinegar_available() -> Optional[str]:
    flatpak = shutil.which("flatpak")
    if not flatpak:
        return None
    try:
        check = subprocess.run(
            [flatpak, "info", APP_ID],
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
            check=False,
        )
    except OSError:
        return None
    return flatpak if check.returncode == 0 else None


def _dedupe_commands(commands: list[list[str]]) -> list[list[str]]:
    out: list[list[str]] = []
    for command in commands:
        if command and command not in out:
            out.append(command)
    return out


def parse_command(value: str) -> list[str]:
    try:
        parts = shlex.split(value)
    except ValueError as exc:
        raise NiceStudioError("Comando do Vinegar inválido: " + str(exc)) from exc
    if not parts:
        raise NiceStudioError("Informe um comando do Vinegar (ex.: flatpak run org.vinegarhq.Vinegar).")
    return parts


def candidate_launch_commands(custom_command: Optional[str] = None) -> list[list[str]]:
    """Return every candidate command line to start Studio through Vinegar, in order."""
    commands: list[list[str]] = []
    if custom_command and custom_command.strip():
        base = parse_command(custom_command.strip())
        commands.append(base)
        lowered = [part.lower() for part in base[1:]]
        # Allow the user to type only "flatpak run org.vinegarhq.Vinegar" or "vinegar";
        # Vinegar expects the "studio" (and optionally "run") subcommand.
        if "studio" not in lowered and len(base) <= 6:
            commands.append(base + ["studio", "run"])
            commands.append(base + ["studio"])
        return _dedupe_commands(commands)

    flatpak = flatpak_vinegar_available()
    if flatpak:
        commands.append([flatpak, "run", APP_ID, "studio", "run"])
        commands.append([flatpak, "run", APP_ID, "studio"])
    for binary in _which_all(("vinegar", "vinegar-cli", "vinegar-bin")):
        commands.append([binary, "studio", "run"])
        commands.append([binary, "studio"])
    return _dedupe_commands(commands)


def describe_launchers() -> str:
    """Human readable summary of what was found for the Vinegar launcher."""
    lines: list[str] = []
    custom = load_config().get("VinegarCommand")
    if custom:
        lines.append("Comando personalizado salvo: " + str(custom))
    flatpak = flatpak_vinegar_available()
    if flatpak:
        lines.append(f"Flatpak encontrado: {flatpak} run {APP_ID} (instalado)")
    else:
        lines.append("Flatpak: org.vinegarhq.Vinegar não encontrado ou não instalado")
    binaries = _which_all(("vinegar", "vinegar-cli", "vinegar-bin"))
    if binaries:
        lines.append("Comandos vinegar encontrados: " + ", ".join(binaries))
    else:
        lines.append("Comando 'vinegar' não encontrado no PATH")
    roots = [str(path) for path in data_roots()]
    lines.append("Pastas de dados do Vinegar: " + (", ".join(roots) if roots else "nenhuma encontrada"))
    prefix = detect_prefix()
    lines.append("Prefixo Wine detectado: " + (str(prefix) if prefix else "não encontrado"))
    return "\n".join(lines)


def _open_log_sink() -> tuple[object, str]:
    fd, name = tempfile.mkstemp(prefix="nicestudio-vinegar-", suffix=".log")
    handle = os.fdopen(fd, "w+b")
    _OPEN_LOG_FILES.append((handle, name))
    return handle, name


def launch_studio(custom_command: Optional[str] = None, wait_seconds: float = 0.9) -> str:
    """Start Roblox Studio through Vinegar, trying every discovered launcher form."""
    cfg = load_config()
    custom = custom_command if custom_command is not None and custom_command.strip() else cfg.get("VinegarCommand")
    if isinstance(custom, str) and not custom.strip():
        custom = None
    commands = candidate_launch_commands(custom if isinstance(custom, str) else None)
    if not commands:
        raise NiceStudioError(
            "Não encontrei o Vinegar (Flatpak org.vinegarhq.Vinegar nem o comando 'vinegar' no PATH). "
            "Instale o Vinegar ou informe um comando personalizado, por exemplo: "
            "flatpak run org.vinegarhq.Vinegar"
        )
    errors: list[str] = []
    for command in commands:
        executable = command[0]
        if os.sep not in executable and shutil.which(executable) is None and not Path(executable).is_file():
            errors.append(f"{executable}: comando não encontrado no PATH")
            continue
        sink, sink_name = _open_log_sink()
        try:
            process = subprocess.Popen(
                command,
                start_new_session=True,
                stdout=subprocess.DEVNULL,
                stderr=sink,
                stdin=subprocess.DEVNULL,
            )
        except OSError as exc:
            errors.append(f"{' '.join(command)}: {exc}")
            continue
        time.sleep(wait_seconds)
        code = process.poll()
        if code is None:
            return "Roblox Studio iniciado pelo Vinegar: " + " ".join(shlex.quote(part) for part in command)
        output = ""
        try:
            sink.seek(0)
            output = sink.read().decode("utf-8", "replace").strip()
        except Exception:
            output = ""
        try:
            sink.close()
            os.unlink(sink_name)
            _OPEN_LOG_FILES.remove((sink, sink_name))
        except Exception:
            pass
        detail = f"{' '.join(command)} (código {code})"
        if output:
            detail += ": " + output.splitlines()[-1][:300]
        errors.append(detail)
    raise NiceStudioError(
        "Não foi possível iniciar o Roblox Studio pelo Vinegar.\n"
        + "\n".join("• " + item for item in errors)
        + "\n\nDica: abra o Vinegar manualmente ou informe o comando correto no campo "
          "\"Comando do Vinegar\" (ex.: flatpak run org.vinegarhq.Vinegar)."
    )


# --------------------------------------------------------------------------- Studio location


def _newest(paths: list[Path]) -> Optional[Path]:
    newest: Optional[Path] = None
    newest_mtime = float("-inf")
    for path in paths:
        try:
            if not path.is_file():
                continue
            modified = path.stat().st_mtime
        except OSError:
            # A Vinegar update can remove a version between discovery and stat().
            continue
        if modified > newest_mtime:
            newest = path
            newest_mtime = modified
    return newest

def locate_studio(prefix: Path) -> tuple[Path, Path]:
    """Return (RobloxStudioBeta.exe, Vinegar version directory)."""
    prefix = prefix.expanduser().resolve()
    root = prefix.parent.parent if prefix.parent.name == "prefixes" else None

    # Current Vinegar releases keep the Studio deployment outside drive_c.
    if root is not None:
        versions = root / "versions"
        candidates = [p / "RobloxStudioBeta.exe" for p in versions.glob("version-*")]
        exe = _newest([p for p in candidates if p.is_file()])
        if exe is not None:
            return exe.resolve(), exe.parent.resolve()

    # Compatibility with older Vinegar layouts that installed Studio into AppData.
    versions_root = prefix / "drive_c" / "users"
    patterns = [
        "*/AppData/Local/Roblox/Versions/version-*/RobloxStudioBeta.exe",
        "*/AppData/Local/Roblox/Versions/*/RobloxStudioBeta.exe",
    ]
    candidates: list[Path] = []
    for pattern in patterns:
        candidates.extend(versions_root.glob(pattern))
    exe = _newest([p for p in candidates if p.is_file()])
    if exe is not None:
        return exe.resolve(), exe.parent.resolve()

    raise NiceStudioError(
        "Não encontrei RobloxStudioBeta.exe. Abra o Vinegar uma vez para concluir a instalação "
        "do Studio e tente novamente."
    )


def studio_pids() -> list[int]:
    """PIDs of running Roblox Studio processes (RobloxStudioBeta.exe under Wine)."""
    pids: list[int] = []
    proc = Path("/proc")
    if not proc.is_dir():
        return pids
    own = os.getpid()
    try:
        entries = list(proc.iterdir())
    except OSError:
        return pids
    for entry in entries:
        if not entry.name.isdigit():
            continue
        pid = int(entry.name)
        if pid == own:
            continue
        try:
            raw = (entry / "cmdline").read_bytes()
        except OSError:
            continue
        text = raw.replace(b"\x00", b" ").decode("utf-8", "replace").lower()
        if "robloxstudiobeta.exe" in text and "nicestudio_vinegar.py" not in text:
            pids.append(pid)
    pids.sort()
    return pids


def running_studio() -> bool:
    if studio_pids():
        return True
    try:
        result = subprocess.run(
            ["ps", "-eo", "args="], check=False, text=True,
            stdout=subprocess.PIPE, stderr=subprocess.DEVNULL,
        )
        return any("RobloxStudioBeta.exe" in line and "nicestudio_vinegar.py" not in line
                   for line in result.stdout.splitlines())
    except OSError:
        return False


# --------------------------------------------------------------------------- theme patching


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(4 * 1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def find_occurrences(path: Path, needle: bytes) -> list[int]:
    hits: list[int] = []
    overlap = len(needle) - 1
    absolute = 0
    carry = b""
    with path.open("rb") as stream:
        while True:
            block = stream.read(8 * 1024 * 1024)
            if not block:
                break
            data = carry + block
            start = 0
            while True:
                index = data.find(needle, start)
                if index < 0:
                    break
                hits.append(absolute - len(carry) + index)
                start = index + 1
            absolute += len(block)
            carry = data[-overlap:] if overlap else b""
    return hits


def read_at(path: Path, offset: int, size: int) -> bytes:
    with path.open("rb") as stream:
        stream.seek(offset)
        data = stream.read(size)
    if len(data) != size:
        raise NiceStudioError(f"Não foi possível ler o executável no deslocamento {offset}.")
    return data


def write_at(path: Path, offset: int, data: bytes) -> None:
    with path.open("r+b") as stream:
        stream.seek(offset)
        stream.write(data)
        stream.flush()
        os.fsync(stream.fileno())


def atomic_write(path: Path, data: bytes) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    try:
        existing_mode = stat.S_IMODE(path.stat().st_mode)
    except FileNotFoundError:
        existing_mode = None
    fd, temp_name = tempfile.mkstemp(prefix=path.name + ".", suffix=".tmp", dir=str(path.parent))
    try:
        with os.fdopen(fd, "wb") as stream:
            stream.write(data)
            stream.flush()
            os.fsync(stream.fileno())
        if existing_mode is not None:
            os.chmod(temp_name, existing_mode)
        os.replace(temp_name, path)
    except Exception:
        try:
            os.unlink(temp_name)
        except OSError:
            pass
        raise


def state_path(prefix: Path, version_dir: Path) -> Path:
    digest = hashlib.sha256(str(prefix.resolve()).encode("utf-8")).hexdigest()[:16]
    state_home = _xdg_dir("XDG_STATE_HOME", Path.home() / ".local" / "state")
    return state_home / "nicestudio-vinegar" / digest / version_dir.name / "state.json"


def read_package_metadata(package_path: Path) -> dict:
    if not package_path.is_file():
        raise NiceStudioError("Selecione um pacote .zip exportado pelo NiceStudio.")
    try:
        with zipfile.ZipFile(package_path, "r") as archive:
            if "metadata.json" not in archive.namelist():
                return {}
            meta = json.loads(archive.read("metadata.json").decode("utf-8-sig"))
            return meta if isinstance(meta, dict) else {}
    except Exception:
        return {}


def read_package(package_path: Path) -> dict[str, bytes]:
    if not package_path.is_file():
        raise NiceStudioError("Selecione um pacote .zip exportado pelo NiceStudio.")
    try:
        with zipfile.ZipFile(package_path, "r") as archive:
            names = set(archive.namelist())
            required = set(THEME_FILES) | {"metadata.json"}
            missing = sorted(required - names)
            if missing:
                raise NiceStudioError("O pacote está incompleto: " + ", ".join(missing))
            meta = json.loads(archive.read("metadata.json").decode("utf-8-sig"))
            if meta.get("Format") != PACKAGE_FORMAT:
                raise NiceStudioError("Formato de pacote não reconhecido pelo NiceStudio.")
            contents = {name: archive.read(name) for name in THEME_FILES}
            for name, raw in contents.items():
                node = json.loads(raw.decode("utf-8-sig"))
                if not isinstance(node, dict) or not isinstance(node.get("Colors"), list):
                    raise NiceStudioError(f"{name} não parece ser um tema válido do Roblox Studio.")
            return contents
    except zipfile.BadZipFile as exc:
        raise NiceStudioError("O arquivo selecionado não é um pacote ZIP válido.") from exc
    except NiceStudioError:
        raise
    except Exception as exc:
        raise NiceStudioError("Não foi possível ler o pacote: " + str(exc)) from exc


def _require_prefix(prefix: Optional[Path]) -> Path:
    if prefix is None:
        raise NiceStudioError("Prefixo Vinegar não encontrado. Informe --prefix /caminho/para/prefixes/studio.")
    return prefix


def apply_package(package_path: Path, prefix: Path) -> str:
    if running_studio():
        raise NiceStudioError("Feche o Roblox Studio antes de aplicar o tema.")
    prefix = prefix.expanduser().resolve()
    if not (prefix / "drive_c").is_dir():
        raise NiceStudioError("A pasta selecionada não parece ser um prefixo Wine do Vinegar (drive_c ausente).")
    exe, version_dir = locate_studio(prefix)
    themes = read_package(package_path)
    target_dir = prefix / "drive_c" / "Platfor" / "Base" / "QtUI" / "themes"
    state_file = state_path(prefix, version_dir)
    state_file.parent.mkdir(parents=True, exist_ok=True)
    backup_dir = state_file.parent / "backup"
    backup_dir.mkdir(parents=True, exist_ok=True)

    existing_state = None
    if state_file.exists():
        try:
            existing_state = json.loads(state_file.read_text(encoding="utf-8"))
        except Exception as exc:
            raise NiceStudioError("O arquivo de backup do NiceStudio está inválido. Ele foi preservado; não vou sobrescrevê-lo.") from exc

    if existing_state:
        if Path(existing_state.get("exe", "")).resolve() != exe:
            raise NiceStudioError("O backup pertence a outra versão do Studio. Restaure a versão anterior antes de aplicar nesta.")
        offsets = [int(value) for value in existing_state.get("offsets", [])]
        if len(offsets) != 2 or any(read_at(exe, offset, 10) != PATCHED_MARKER for offset in offsets):
            raise NiceStudioError("O executável não corresponde ao backup registrado. Nenhuma alteração foi feita.")
        expected_hash = existing_state.get("patched_sha256")
        if expected_hash and sha256_file(exe).lower() != expected_hash.lower():
            raise NiceStudioError("O executável foi alterado desde a última aplicação. Restaure/reinstale essa versão antes de continuar.")
        original_hash = existing_state.get("original_sha256")
        theme_backup_dir = Path(existing_state["theme_backup_dir"])
        original_theme_state = existing_state.get("original_themes", {})
        # Reapplying a package must not replace the original rollback copies.
    else:
        originals = find_occurrences(exe, ORIGINAL_MARKER)
        patched = find_occurrences(exe, PATCHED_MARKER)
        if len(originals) != 2 or patched:
            if len(patched) == 2:
                raise NiceStudioError("O executável já está redirecionado, mas não há backup deste NiceStudio. Não vou alterar um patch desconhecido.")
            raise NiceStudioError(
                f"Não encontrei exatamente 2 marcadores de tema no executável (encontrei {len(originals)}). "
                "Esta versão pode ter mudado; nada foi alterado."
            )
        offsets = originals
        original_hash = sha256_file(exe)
        theme_backup_dir = backup_dir / "themes"
        theme_backup_dir.mkdir(parents=True, exist_ok=True)
        original_theme_state = {}
        for name in THEME_FILES:
            current = target_dir / name
            existed = current.is_file()
            original_theme_state[name] = existed
            if existed:
                shutil.copy2(current, theme_backup_dir / name)
        state = {
            "Format": "NiceStudioVinegarState/1",
            "exe": str(exe),
            "version_dir": str(version_dir),
            "exe_size": exe.stat().st_size,
            "offsets": offsets,
            "original_sha256": original_hash,
            "original_marker_hex": ORIGINAL_MARKER.hex(),
            "patched_marker_hex": PATCHED_MARKER.hex(),
            "original_themes": original_theme_state,
            "theme_backup_dir": str(theme_backup_dir),
            "applied_utc": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime()),
        }
        state_file.write_text(json.dumps(state, indent=2), encoding="utf-8")

    written_themes: list[Path] = []
    previous_theme_files: dict[str, Optional[bytes]] = {}
    modified_offsets: list[int] = []
    try:
        for name in THEME_FILES:
            current_path = target_dir / name
            previous_theme_files[name] = current_path.read_bytes() if current_path.is_file() else None
        for name, raw in themes.items():
            path = target_dir / name
            atomic_write(path, raw)
            written_themes.append(path)
        if not existing_state:
            for offset in offsets:
                if read_at(exe, offset, 10) != ORIGINAL_MARKER:
                    raise NiceStudioError("O executável mudou durante a aplicação. A operação foi cancelada.")
            for offset in offsets:
                write_at(exe, offset, PATCHED_MARKER)
                modified_offsets.append(offset)
        if any(read_at(exe, offset, 10) != PATCHED_MARKER for offset in offsets):
            raise NiceStudioError("A validação após a aplicação falhou.")
        state = json.loads(state_file.read_text(encoding="utf-8"))
        state["patched_sha256"] = sha256_file(exe)
        state["package"] = str(package_path.resolve())
        state["last_applied_utc"] = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
        state_file.write_text(json.dumps(state, indent=2), encoding="utf-8")
    except Exception:
        # Roll back only the writes made by this attempt; keep the saved backup for inspection.
        for offset in modified_offsets:
            try:
                if read_at(exe, offset, 10) == PATCHED_MARKER:
                    write_at(exe, offset, ORIGINAL_MARKER)
            except Exception:
                pass
        for name, previous_data in previous_theme_files.items():
            path = target_dir / name
            try:
                if previous_data is None:
                    if path.exists():
                        path.unlink()
                else:
                    atomic_write(path, previous_data)
            except Exception:
                pass
        if not existing_state:
            try:
                state_file.unlink(missing_ok=True)
                shutil.rmtree(backup_dir, ignore_errors=True)
            except Exception:
                pass
        raise

    meta = read_package_metadata(package_path)
    scheme = meta.get("ScriptScheme")
    extra = f" Esquema de cores dos scripts: {scheme}." if scheme else ""
    return f"Tema aplicado ao Vinegar. Versão do Studio: {version_dir.name}.{extra} Backup em {state_file.parent}."


def restore(prefix: Path) -> str:
    if running_studio():
        raise NiceStudioError("Feche o Roblox Studio antes de restaurar.")
    prefix = prefix.expanduser().resolve()
    exe, version_dir = locate_studio(prefix)
    state_file = state_path(prefix, version_dir)
    if not state_file.is_file():
        raise NiceStudioError("Não existe backup do NiceStudio para esta versão do Studio.")
    state = json.loads(state_file.read_text(encoding="utf-8"))
    if Path(state.get("exe", "")).resolve() != exe:
        raise NiceStudioError("O backup aponta para outro executável. Nenhum arquivo foi alterado.")
    offsets = [int(value) for value in state.get("offsets", [])]
    if len(offsets) != 2:
        raise NiceStudioError("O backup dos deslocamentos está inválido.")
    current_hash = sha256_file(exe)
    expected_hash = state.get("patched_sha256")
    if expected_hash and current_hash.lower() != expected_hash.lower():
        raise NiceStudioError(
            "O executável mudou depois da aplicação (por exemplo, uma atualização do Vinegar/Roblox). "
            "Por segurança, não vou restaurar bytes sobre uma versão diferente. O backup foi mantido."
        )
    for offset in offsets:
        current = read_at(exe, offset, 10)
        if current not in (PATCHED_MARKER, ORIGINAL_MARKER):
            raise NiceStudioError("O executável contém bytes inesperados. Restauração cancelada; backup mantido.")

    target_dir = prefix / "drive_c" / "Platfor" / "Base" / "QtUI" / "themes"
    backup_dir = Path(state["theme_backup_dir"])
    for name in THEME_FILES:
        if state.get("original_themes", {}).get(name, False) and not (backup_dir / name).is_file():
            raise NiceStudioError(f"Backup de {name} não encontrado. Nada foi alterado.")

    for offset in offsets:
        if read_at(exe, offset, 10) == PATCHED_MARKER:
            write_at(exe, offset, ORIGINAL_MARKER)
    restored_hash = sha256_file(exe)
    original_hash = state.get("original_sha256")
    if original_hash and restored_hash.lower() != original_hash.lower():
        raise NiceStudioError("Os marcadores foram restaurados, mas o hash do executável não confere com o original. O backup foi mantido para inspeção.")

    for name in THEME_FILES:
        path = target_dir / name
        if state.get("original_themes", {}).get(name, False):
            shutil.copy2(backup_dir / name, path)
        elif path.exists():
            path.unlink()
    state_file.unlink()
    return "Roblox Studio restaurado. Os temas anteriores foram recuperados e o backup desta versão foi removido."


# --------------------------------------------------------------------------- Linux CPU cap


def _clock_ticks() -> float:
    try:
        return float(os.sysconf("SC_CLK_TCK"))
    except (AttributeError, ValueError, OSError):
        return 100.0


def _read_total_cpu() -> tuple[int, int]:
    try:
        with open("/proc/stat", "r", encoding="utf-8") as stream:
            line = stream.readline()
    except OSError:
        return 0, 0
    parts = line.split()
    if not parts or parts[0] != "cpu":
        return 0, 0
    try:
        values = [int(item) for item in parts[1:9]]
    except ValueError:
        return 0, 0
    if len(values) < 4:
        return 0, 0
    idle = values[3] + (values[4] if len(values) > 4 else 0)
    return sum(values), idle


def _parse_proc_stat(raw: str) -> Optional[tuple[int, str]]:
    """Parse Linux /proc/<pid>/stat without assuming the comm field has no spaces."""
    end = raw.rfind(")")
    if end < 0:
        return None
    fields = raw[end + 2:].split()
    if len(fields) < 13:
        return None
    try:
        ticks = int(fields[11]) + int(fields[12])
    except ValueError:
        return None
    return ticks, fields[0]


def _read_process_stats(pid: int) -> Optional[tuple[int, str]]:
    try:
        raw = Path(f"/proc/{pid}/stat").read_text(encoding="utf-8", errors="replace")
    except OSError:
        return None
    return _parse_proc_stat(raw)


def _should_throttle(delta_total: int, used: int, allowed: float) -> bool:
    # A failed /proc/stat sample must never be interpreted as zero CPU allowance.
    return delta_total > 0 and used > 0 and used > allowed


def _process_can_be_stopped(state: str) -> bool:
    # Do not resume processes that were already stopped by the user or a debugger.
    return state not in ("T", "t", "Z", "X", "x")


def _cpu_cap_lock_path() -> Path:
    state_home = _xdg_dir("XDG_STATE_HOME", Path.home() / ".local" / "state")
    return state_home / "nicestudio-vinegar" / "cpu-cap.lock"


def cpu_cap_loop(limit_percent: float = CPU_LIMIT_DEFAULT, interval: float = 0.1,
                 stop_event: Optional[threading.Event] = None, report=None) -> str:
    """Keep Roblox Studio below limit_percent of the whole machine's CPU capacity.

    Every interval the loop reads /proc/stat and /proc/<pid>/stat, calculates how many CPU
    ticks Studio used versus the allowed share, and pauses it with SIGSTOP for the excess
    fraction of the next interval (SIGCONT resumes it). Uses only Linux /proc and signals.
    """
    if not Path("/proc/stat").is_file():
        raise NiceStudioError("O limite de CPU automático está disponível apenas no Linux (/proc/stat não encontrado).")
    limit_percent = parse_limit(limit_percent)
    lock_handle = None
    try:
        import fcntl  # Linux only
        lock_path = _cpu_cap_lock_path()
        lock_path.parent.mkdir(parents=True, exist_ok=True)
        lock_handle = open(lock_path, "w")
        try:
            fcntl.flock(lock_handle.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError as exc:
            lock_handle.close()
            lock_handle = None
            raise NiceStudioError("O limite de CPU do NiceStudio já está ativo em outra janela ou terminal.") from exc
    except ImportError:
        lock_handle = None

    prev_total, _prev_idle = _read_total_cpu()
    previous: dict[int, int] = {}
    stopped: set[int] = set()
    last_report = 0.0
    try:
        while not (stop_event is not None and stop_event.is_set()):
            cycle_start = time.monotonic()
            if stop_event is not None:
                stop_event.wait(interval)
            else:
                time.sleep(interval)
            if stop_event is not None and stop_event.is_set():
                break
            current_total, _ = _read_total_cpu()
            pids = studio_pids()
            current: dict[int, int] = {}
            process_states: dict[int, str] = {}
            for pid in pids:
                sample = _read_process_stats(pid)
                if sample is not None:
                    current[pid], process_states[pid] = sample
            delta_total = max(0, current_total - prev_total)
            allowed = delta_total * (limit_percent / 100.0)
            used = 0
            for pid, ticks in current.items():
                old = previous.get(pid, ticks)
                used += max(0, ticks - old)
            previous = current
            prev_total = current_total
            for pid in list(stopped):
                if pid not in current:
                    stopped.discard(pid)

            stop_sec = 0.0
            if _should_throttle(delta_total, used, allowed):
                fraction = max(0.0, min(0.95, 1.0 - (allowed / float(used))))
                stop_sec = interval * fraction
                for pid in sorted(current):
                    if not _process_can_be_stopped(process_states.get(pid, "T")):
                        continue
                    try:
                        os.kill(pid, signal.SIGSTOP)
                        stopped.add(pid)
                    except OSError:
                        pass
                if stop_sec > 0:
                    if stop_event is not None:
                        stop_event.wait(stop_sec)
                    else:
                        time.sleep(stop_sec)
                for pid in list(stopped):
                    try:
                        os.kill(pid, signal.SIGCONT)
                    except OSError:
                        pass
                    stopped.discard(pid)

            if report is not None:
                now = time.monotonic()
                if now - last_report >= 1.0:
                    last_report = now
                    percent = (100.0 * used / float(delta_total)) if delta_total > 0 else 0.0
                    try:
                        report(len(current), percent, stop_sec)
                    except Exception:
                        pass

            elapsed = time.monotonic() - cycle_start
            remaining = interval - elapsed
            if remaining > 0:
                if stop_event is not None:
                    stop_event.wait(remaining)
                else:
                    time.sleep(remaining)
    finally:
        for pid in list(stopped):
            try:
                os.kill(pid, signal.SIGCONT)
            except OSError:
                pass
        stopped.clear()
        if lock_handle is not None:
            try:
                lock_handle.close()
            except Exception:
                pass
    return "Limite de CPU encerrado."


def _print_cpu_report(count: int, percent: float, stop_sec: float) -> None:
    if count > 0:
        print(
            f"Roblox Studio: {count} processo(s) · uso de CPU medido: {percent:.1f}% · pausa aplicada: {stop_sec * 1000:.0f} ms",
            flush=True,
        )


# --------------------------------------------------------------------------- fonts (TTF/OTF)


def _parse_sfnt_names(data: bytes) -> tuple[Optional[str], Optional[str]]:
    """Read family/style names from the SFNT 'name' table of a TTF/OTF file."""
    if len(data) < 12 or data[:4] == b"ttcf":
        return None, None
    num_tables = struct.unpack_from(">H", data, 4)[0]
    if num_tables <= 0 or len(data) < 12 + num_tables * 16:
        return None, None
    name_offset = None
    for index in range(num_tables):
        record = 12 + index * 16
        if data[record:record + 4] == b"name":
            name_offset = struct.unpack_from(">I", data, record + 8)[0]
            break
    if name_offset is None or name_offset + 6 > len(data):
        return None, None
    _fmt, count, string_offset = struct.unpack_from(">HHH", data, name_offset)
    string_base = name_offset + string_offset
    families: dict[int, tuple[int, str]] = {}
    styles: dict[int, tuple[int, str]] = {}
    for index in range(count):
        record = name_offset + 6 + index * 12
        if record + 12 > len(data):
            break
        platform_id, encoding_id, language_id, name_id, length, offset = struct.unpack_from(">HHHHHH", data, record)
        if name_id not in (1, 2, 16, 17):
            continue
        start = string_base + offset
        raw = data[start:start + length]
        if not raw or len(raw) != length:
            continue
        if platform_id in (0, 3):
            try:
                text = raw.decode("utf-16-be")
            except UnicodeDecodeError:
                continue
        elif platform_id == 1 and encoding_id == 0:
            text = raw.decode("latin-1")
        else:
            continue
        text = text.replace("\x00", "").strip()
        if not text:
            continue
        score = 1
        if platform_id == 3:
            score = 8 if language_id == 0x0409 else 4
        elif platform_id == 0:
            score = 2
        bucket = families if name_id in (1, 16) else styles
        existing = bucket.get(name_id)
        if existing is None or score > existing[0]:
            bucket[name_id] = (score, text)
    family = families.get(16, families.get(1))
    style = styles.get(17, styles.get(2))
    return (family[1] if family else None, style[1] if style else None)


def font_family_from_file(path: Path) -> Optional[str]:
    try:
        data = path.read_bytes()
    except OSError:
        return None
    try:
        family, _style = _parse_sfnt_names(data)
        return family
    except Exception:
        return None


def _font_targets(version_dir: Path) -> list[Path]:
    targets: list[Path] = []
    for sub in ("StudioFonts", "content/fonts"):
        folder = version_dir / sub
        if not folder.is_dir():
            continue
        try:
            entries = sorted(folder.iterdir())
        except OSError:
            continue
        for entry in entries:
            if not entry.is_file():
                continue
            if entry.suffix.lower() not in FONT_EXTENSIONS:
                continue
            if not any(entry.name.lower().startswith(prefix.lower()) for prefix in FONT_TARGET_PREFIXES):
                continue
            targets.append(entry)
    return targets


def _global_settings_files(prefix: Path) -> list[Path]:
    out: list[Path] = []
    users = prefix / "drive_c" / "users"
    if users.is_dir():
        for path in sorted(users.glob("*/AppData/Local/Roblox/GlobalSettings_13.xml")):
            if path.is_file():
                out.append(path)
    return out


def _replace_qfont_family(xml: str, family: str) -> str:
    def repl(match: "re.Match[str]") -> str:
        value = match.group(2)
        comma = value.find(",")
        rest = value[comma:] if comma >= 0 else ""
        old_family = value[:comma] if comma >= 0 else value
        if old_family == family:
            return match.group(0)
        return match.group(1) + family + rest + match.group(3)

    return Q_FONT_RE.sub(repl, xml)


def _load_font_manifest(manifest_path: Path) -> dict:
    manifest: dict = {"Format": "NiceStudioVinegarFonts/1", "files": [], "global_settings": []}
    if not manifest_path.is_file():
        return manifest
    try:
        existing = json.loads(manifest_path.read_text(encoding="utf-8"))
    except Exception as exc:
        raise NiceStudioError(
            "O manifesto de backup de fontes esta invalido. O backup foi preservado; "
            "nao vou aplicar outra fonte ate que ele seja recuperado."
        ) from exc
    if not isinstance(existing, dict) or existing.get("Format") != "NiceStudioVinegarFonts/1":
        raise NiceStudioError("Formato de backup de fontes desconhecido. O backup foi preservado.")
    for key in ("files", "global_settings"):
        values = existing.get(key, [])
        if not isinstance(values, list) or any(not isinstance(item, str) or not item for item in values):
            raise NiceStudioError(f"A lista {key} do backup de fontes esta invalida. O backup foi preservado.")
        manifest[key] = list(dict.fromkeys(values))
    for key in ("family", "source_file", "applied_utc"):
        if key in existing:
            manifest[key] = existing[key]
    return manifest

def apply_font(prefix: Path, font_file: Path, family: Optional[str] = None) -> str:
    """Replace Studio's Builder/Fira font files with the given TTF/OTF and update QFont prefs."""
    if running_studio():
        raise NiceStudioError("Feche o Roblox Studio antes de aplicar a fonte.")
    prefix = prefix.expanduser().resolve()
    if not (prefix / "drive_c").is_dir():
        raise NiceStudioError("A pasta selecionada não parece ser um prefixo Wine do Vinegar (drive_c ausente).")
    _exe, version_dir = locate_studio(prefix)
    font_file = font_file.expanduser().resolve()
    if not font_file.is_file():
        raise NiceStudioError("Arquivo de fonte não encontrado: " + str(font_file))
    if font_file.suffix.lower() not in FONT_EXTENSIONS:
        raise NiceStudioError("Escolha um arquivo de fonte .ttf ou .otf (ex.: Times New Roman).")
    data = font_file.read_bytes()
    if len(data) < 12 or data[:4] not in (b"\x00\x01\x00\x00", b"OTTO", b"true", b"ttcf"):
        raise NiceStudioError("O arquivo selecionado não parece ser uma fonte TTF/OTF válida.")
    if data[:4] == b"ttcf":
        raise NiceStudioError("Arquivos .ttc (coleção de fontes) não são suportados. Escolha um .ttf ou .otf individual.")
    detected_family, _detected_style = _parse_sfnt_names(data)
    family = (family or "").strip() or detected_family or font_file.stem

    targets = _font_targets(version_dir)
    global_files = _global_settings_files(prefix)
    if not targets and not global_files:
        raise NiceStudioError("Não encontrei arquivos de fonte do Roblox Studio nesta versão do Vinegar.")

    state_dir = state_path(prefix, version_dir).parent
    backup_dir = state_dir / "fonts-backup"
    manifest_path = backup_dir / "manifest.json"
    manifest = _load_font_manifest(manifest_path)

    replaced = 0
    failed: list[str] = []
    for target in targets:
        rel = target.relative_to(version_dir).as_posix()
        backup_file = backup_dir / "version" / rel
        try:
            if not backup_file.is_file():
                backup_file.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(target, backup_file)
            if rel not in manifest["files"]:
                manifest["files"].append(rel)
            atomic_write(target, data)
            replaced += 1
        except OSError as exc:
            failed.append(f"{target.name}: {exc}")

    changed_global = 0
    for settings in global_files:
        rel = settings.relative_to(prefix / "drive_c").as_posix()
        backup_file = backup_dir / "prefix" / rel
        try:
            if not backup_file.is_file():
                backup_file.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(settings, backup_file)
            if rel not in manifest["global_settings"]:
                manifest["global_settings"].append(rel)
            try:
                xml = settings.read_text(encoding="utf-8")
            except UnicodeDecodeError:
                xml = settings.read_text(encoding="utf-8", errors="replace")
            updated = _replace_qfont_family(xml, family)
            if updated != xml:
                atomic_write(settings, updated.encode("utf-8"))
                changed_global += 1
        except OSError as exc:
            failed.append(f"{settings.name}: {exc}")

    manifest["family"] = family
    manifest["source_file"] = font_file.name
    manifest["applied_utc"] = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
    atomic_write(manifest_path, json.dumps(manifest, indent=2, ensure_ascii=False).encode("utf-8"))

    if replaced == 0 and changed_global == 0 and failed:
        raise NiceStudioError("Não foi possível aplicar a fonte:\n" + "\n".join("• " + item for item in failed))

    message = (
        f'Fonte "{family}" aplicada ao Roblox Studio ({replaced} arquivo(s) de fonte substituído(s)'
        + (f", {changed_global} preferência(s) de fonte atualizada(s)" if changed_global else "")
        + f"). Originais guardados em {backup_dir}."
    )
    if failed:
        message += "\nAlguns arquivos não puderam ser alterados:\n" + "\n".join("• " + item for item in failed)
    return message


def _safe_manifest_child(root: Path, relative: str) -> Path:
    if not isinstance(relative, str) or not relative.strip() or "\\" in relative:
        raise NiceStudioError("O manifesto de backup contem um caminho invalido.")
    child = Path(relative)
    if child.is_absolute() or any(part in ("", ".", "..") for part in child.parts):
        raise NiceStudioError("O manifesto de backup contem um caminho fora da pasta permitida.")
    resolved_root = root.resolve()
    resolved_child = (resolved_root / child).resolve()
    try:
        resolved_child.relative_to(resolved_root)
    except ValueError as exc:
        raise NiceStudioError("O manifesto tenta acessar arquivos fora da pasta permitida.") from exc
    return resolved_child


def restore_fonts(prefix: Path) -> str:
    if running_studio():
        raise NiceStudioError("Feche o Roblox Studio antes de restaurar as fontes.")
    prefix = prefix.expanduser().resolve()
    _exe, version_dir = locate_studio(prefix)
    state_dir = state_path(prefix, version_dir).parent
    backup_dir = state_dir / "fonts-backup"
    manifest_path = backup_dir / "manifest.json"
    if not manifest_path.is_file():
        raise NiceStudioError("Nao existe backup de fontes do NiceStudio para esta versao do Studio.")
    try:
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    except Exception as exc:
        raise NiceStudioError("O manifesto de backup de fontes esta invalido.") from exc
    if not isinstance(manifest, dict) or manifest.get("Format") != "NiceStudioVinegarFonts/1":
        raise NiceStudioError("O manifesto de backup de fontes esta invalido.")
    files = manifest.get("files", [])
    global_files = manifest.get("global_settings", [])
    if not isinstance(files, list) or not isinstance(global_files, list):
        raise NiceStudioError("A lista de arquivos no manifesto de backup esta invalida.")
    if not files and not global_files:
        raise NiceStudioError("O backup nao contem arquivos de fonte para restaurar.")

    # Validate every path and backup before changing anything or deleting the backup.
    plan: list[tuple[Path, Path]] = []
    version_backup_root = backup_dir / "version"
    prefix_backup_root = backup_dir / "prefix"
    drive_c = prefix / "drive_c"
    for rel in files:
        backup_file = _safe_manifest_child(version_backup_root, rel)
        target = _safe_manifest_child(version_dir, rel)
        if not backup_file.is_file():
            raise NiceStudioError(f"Backup de fonte ausente: {rel}. Nenhum arquivo foi alterado.")
        plan.append((backup_file, target))
    for rel in global_files:
        backup_file = _safe_manifest_child(prefix_backup_root, rel)
        target = _safe_manifest_child(drive_c, rel)
        if not backup_file.is_file():
            raise NiceStudioError(f"Backup de preferencias ausente: {rel}. Nenhum arquivo foi alterado.")
        plan.append((backup_file, target))

    restored = len(files)
    global_restored = len(global_files)
    for backup_file, target in plan:
        atomic_write(target, backup_file.read_bytes())
    # Keep the full backup if any previous step fails; delete only after success.
    shutil.rmtree(backup_dir)
    suffix = f" + {global_restored} preferencia(s) de fonte" if global_restored else ""
    return f"Fontes originais do Roblox Studio restauradas ({restored} arquivo(s) de fonte{suffix})."

def describe_applied_font(prefix: Optional[Path]) -> str:
    if prefix is None:
        return "Nenhuma fonte personalizada aplicada (prefixo do Vinegar não encontrado)."
    try:
        prefix = prefix.expanduser().resolve()
        _exe, version_dir = locate_studio(prefix)
        manifest_path = state_path(prefix, version_dir).parent / "fonts-backup" / "manifest.json"
        if not manifest_path.is_file():
            return "Nenhuma fonte personalizada aplicada nesta versão do Studio."
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        family = manifest.get("family") or "?"
        source = manifest.get("source_file") or "?"
        return f"Fonte aplicada no Studio: {family} ({source})."
    except Exception:
        return "Nenhuma fonte personalizada aplicada nesta versão do Studio."


# --------------------------------------------------------------------------- GUI


def _window_size(screen_width: int, screen_height: int) -> tuple[int, int]:
    """Keep the Linux GUI within smaller laptop and virtual-display resolutions."""
    return (
        max(420, min(780, screen_width - 40)),
        max(400, min(660, screen_height - 80)),
    )


def gui() -> None:
    try:
        import tkinter as tk
        from tkinter import filedialog, messagebox, ttk
    except Exception as exc:
        raise NiceStudioError(
            "Tkinter não está instalado. No Debian/Ubuntu instale com: sudo apt install python3-tk. "
            "Você também pode usar o modo de terminal (--help)."
        ) from exc

    # Tkinter variables require a default root window. Create Tk before
    # constructing StringVar/BooleanVar, otherwise Linux exits with:
    # "Too early to create variable: no default root window".
    root = tk.Tk()
    root.title("NiceStudio · Vinegar para Linux")
    screen_width = root.winfo_screenwidth()
    screen_height = root.winfo_screenheight()
    window_width, window_height = _window_size(screen_width, screen_height)
    wrap_length = max(360, window_width - 60)
    root.geometry(f"{window_width}x{window_height}")
    root.minsize(min(680, window_width), min(520, window_height))

    cfg = load_config()
    language_var = tk.StringVar(value="日本語" if cfg.get("Language") == "ja" else "Português")

    prefix_var = tk.StringVar(value=str(cfg.get("Prefix") or detect_prefix() or ""))
    package_var = tk.StringVar(value=str(cfg.get("LastPackage") or ""))
    vinegar_var = tk.StringVar(value=str(cfg.get("VinegarCommand") or ""))
    detected_var = tk.StringVar(value=describe_launchers())
    cap_var = tk.BooleanVar(value=bool(cfg.get("CpuCapEnabled", True)))
    limit_var = tk.StringVar(value=str(cfg.get("CpuLimitPercent") or "20"))
    font_var = tk.StringVar(value=str(cfg.get("FontFile") or ""))
    family_var = tk.StringVar(value=str(cfg.get("FontFamily") or ""))
    status_var = tk.StringVar(value="Selecione o pacote .zip exportado pelo NiceStudio.")
    cap_status_var = tk.StringVar(value="Limite de CPU inativo.")
    font_status_var = tk.StringVar(value=describe_applied_font(detect_prefix()))

    cap_state: dict = {"thread": None, "stop": None}
    log_lines: dict = {}

    def prefix_or_error() -> Path:
        value = prefix_var.get().strip()
        if not value:
            raise NiceStudioError("Vinegarのprefixes/studioフォルダーを指定してください。" if japanese() else "Informe a pasta prefixes/studio do Vinegar.")
        return Path(value)

    def persist() -> None:
        try:
            save_config({
                "Prefix": prefix_var.get().strip() or None,
                "VinegarCommand": vinegar_var.get().strip() or None,
                "LastPackage": package_var.get().strip() or None,
                "CpuCapEnabled": bool(cap_var.get()),
                "CpuLimitPercent": limit_var.get().strip() or "20",
                "FontFile": font_var.get().strip() or None,
                "FontFamily": family_var.get().strip() or None,
                "Language": "ja" if language_var.get() == "日本語" else "pt",
            })
        except Exception:
            pass

    def action(fn) -> None:
        try:
            persist()
            result = fn()
            status_var.set(result)
            messagebox.showinfo("NiceStudio · Vinegar", result)
        except Exception as exc:
            status_var.set(str(exc))
            messagebox.showerror("NiceStudio · Vinegar", str(exc))

    header = tk.Frame(root, padx=20, pady=14)
    header.pack(fill="x")
    tk.Label(header, text="NiceStudio · Vinegar", font=("TkDefaultFont", 16, "bold")).pack(anchor="w")
    tk.Label(
        header,
        text="Companheiro Linux: aplica temas e cores de scripts, limita a CPU do Studio a 20% e troca as fontes do Roblox Studio.",
        wraplength=wrap_length, justify="left",
    ).pack(anchor="w", pady=(4, 0))

    language_row = tk.Frame(header)
    language_row.pack(anchor="e", pady=(4, 0))
    tk.Label(language_row, text="Idioma").pack(side="left", padx=(0, 6))
    language_choice = ttk.Combobox(
        language_row, textvariable=language_var,
        values=("Português", "日本語"), state="readonly", width=12,
    )
    language_choice.pack(side="left")
    notebook = ttk.Notebook(root)
    notebook.pack(fill="both", expand=True, padx=16, pady=(0, 8))

    # ---------------- tab: theme ----------------
    theme_tab = ttk.Frame(notebook, padding=14)
    notebook.add(theme_tab, text="Tema e cores dos scripts")

    ttk.Label(theme_tab, text="Prefixo Wine do Vinegar (pasta prefixes/studio):").pack(anchor="w")
    row = tk.Frame(theme_tab)
    row.pack(fill="x", pady=(3, 12))
    tk.Entry(row, textvariable=prefix_var).pack(side="left", fill="x", expand=True)

    def pick_prefix() -> None:
        selected = filedialog.askdirectory(title="Vinegarのprefixes/studioフォルダーを選択" if japanese() else "Selecione a pasta prefixes/studio do Vinegar")
        if selected:
            prefix_var.set(selected)
            font_status_var.set(describe_applied_font(Path(selected)))

    tk.Button(row, text="Localizar…", command=pick_prefix).pack(side="left", padx=(8, 0))

    ttk.Label(theme_tab, text="Pacote de tema (.zip) exportado pelo NiceStudio:").pack(anchor="w")
    prow = tk.Frame(theme_tab)
    prow.pack(fill="x", pady=(3, 14))
    tk.Entry(prow, textvariable=package_var).pack(side="left", fill="x", expand=True)

    def pick_package() -> None:
        selected = filedialog.askopenfilename(
            title="NiceStudioからエクスポートしたパッケージを選択" if japanese() else "Selecione o pacote exportado pelo NiceStudio",
            filetypes=[(("NiceStudioパッケージ" if japanese() else "Pacote NiceStudio"), "*.zip"), (("すべてのファイル" if japanese() else "Todos os arquivos"), "*.*")],
        )
        if selected:
            package_var.set(selected)

    tk.Button(prow, text="Selecionar…", command=pick_package).pack(side="left", padx=(8, 0))

    buttons = tk.Frame(theme_tab)
    buttons.pack(fill="x", pady=(4, 10))
    tk.Button(
        buttons, text="Aplicar tema e cores dos scripts", height=2,
        command=lambda: action(lambda: apply_package(Path(package_var.get()), prefix_or_error())),
    ).pack(side="left", padx=(0, 8))
    tk.Button(
        buttons, text="Restaurar backup", height=2,
        command=lambda: action(lambda: restore(prefix_or_error())),
    ).pack(side="left", padx=(0, 8))

    tk.Label(
        theme_tab,
        text="O pacote já inclui as cores do editor de scripts (Presets) e os temas escuro/claro. "
             "Feche o Roblox Studio antes de aplicar ou restaurar. Toolbox, Terrain, Asset Manager e "
             "notificações que dependem de módulos próprios podem manter as cores originais.",
        wraplength=wrap_length, justify="left", anchor="w",
    ).pack(fill="x", pady=(4, 0))

    # ---------------- tab: launch + CPU ----------------
    start_tab = ttk.Frame(notebook, padding=14)
    notebook.add(start_tab, text="Iniciar Studio e CPU")

    ttk.Label(start_tab, text="Comando do Vinegar (opcional — deixe vazio para detectar automaticamente):").pack(anchor="w")
    lrow = tk.Frame(start_tab)
    lrow.pack(fill="x", pady=(3, 6))
    tk.Entry(lrow, textvariable=vinegar_var).pack(side="left", fill="x", expand=True)

    def detect_clicked() -> None:
        detected_var.set(describe_launchers())

    tk.Button(lrow, text="Detectar", command=detect_clicked).pack(side="left", padx=(8, 0))
    tk.Label(
        start_tab, textvariable=detected_var, justify="left", anchor="w", relief="groove", padx=8, pady=6,
        wraplength=wrap_length,
    ).pack(fill="x", pady=(0, 10))

    crow = tk.Frame(start_tab)
    crow.pack(fill="x", pady=(0, 6))
    tk.Checkbutton(crow, text="Limitar o uso de CPU do Roblox Studio a", variable=cap_var).pack(side="left")
    limit_entry = tk.Entry(crow, textvariable=limit_var, width=6)
    limit_entry.pack(side="left", padx=(6, 4))
    tk.Label(crow, text="% do total da máquina (recomendado: 20)").pack(side="left")

    def run_cap_thread() -> None:
        limit = parse_limit(limit_var.get())
        stop = threading.Event()
        result: dict = {}

        def report(count: int, percent: float, stop_sec: float) -> None:
            text = (f"Studio: {count} プロセス · CPU使用率: {percent:.1f}% · 一時停止: {stop_sec * 1000:.0f} ms" if japanese() else f"Studio: {count} processo(s) · uso medido: {percent:.1f}% · pausa: {stop_sec * 1000:.0f} ms")
            try:
                root.after(0, lambda t=text: cap_status_var.set(t))
            except Exception:
                pass

        def worker() -> None:
            try:
                cpu_cap_loop(limit_percent=limit, stop_event=stop, report=report)
            except Exception as exc:
                result["error"] = str(exc)

        thread = threading.Thread(target=worker, name="nicestudio-cpu-cap", daemon=True)
        cap_state["thread"] = thread
        cap_state["stop"] = stop
        thread.start()

        def check_error() -> None:
            if result.get("error"):
                cap_status_var.set(("CPU制限：" if japanese() else "Limite de CPU: ") + result["error"])
                messagebox.showerror("NiceStudio · CPU", result["error"])

        root.after(300, check_error)

    def start_cap_clicked() -> None:
        persist()
        existing = cap_state.get("thread")
        if existing is not None and existing.is_alive():
            messagebox.showinfo("NiceStudio · CPU", "このウィンドウではCPU制限はすでに有効です。" if japanese() else "O limite de CPU já está ativo nesta janela.")
            return
        run_cap_thread()
        cap_status_var.set((f"CPU制限 {parse_limit(limit_var.get()):.0f}% を有効化しています…" if japanese() else f"Ativando limite de {parse_limit(limit_var.get()):.0f}% de CPU…"))

    def stop_cap_clicked() -> None:
        stop = cap_state.get("stop")
        thread = cap_state.get("thread")
        if stop is not None:
            stop.set()
        if thread is not None and thread.is_alive():
            thread.join(timeout=1.5)
        cap_status_var.set("CPU制限を停止しました。Studioは通常どおり動作しています。" if japanese() else "Limite de CPU parado. O Studio voltou a rodar sem pausas.")

    cap_buttons = tk.Frame(start_tab)
    cap_buttons.pack(fill="x", pady=(0, 4))
    tk.Button(cap_buttons, text="Ativar limite de CPU agora", command=start_cap_clicked).pack(side="left", padx=(0, 8))
    tk.Button(cap_buttons, text="Parar limite de CPU", command=stop_cap_clicked).pack(side="left")
    tk.Label(start_tab, textvariable=cap_status_var, anchor="w", justify="left").pack(fill="x", pady=(2, 12))

    def launch_clicked() -> None:
        try:
            persist()
            custom = vinegar_var.get().strip() or None
            if cap_var.get():
                existing = cap_state.get("thread")
                if existing is None or not existing.is_alive():
                    run_cap_thread()
            result = launch_studio(custom)
            cap_status_var.set(result if not cap_var.get() else cap_status_var.get() + (" · CPU制限有効" if japanese() else " · limite de CPU ativo"))
            status_var.set(result)
            messagebox.showinfo("NiceStudio · Vinegar", result)
        except Exception as exc:
            cap_status_var.set(str(exc))
            messagebox.showerror("NiceStudio · Vinegar", str(exc))

    tk.Button(start_tab, text="Abrir Roblox Studio pelo Vinegar", height=2, command=launch_clicked).pack(fill="x", pady=(4, 0))
    tk.Label(
        start_tab,
        text="O limite usa amostragem de /proc e pausas SIGSTOP/SIGCONT a cada 100 ms. "
             "Ele só vale enquanto este utilitário estiver aberto (ou com --cpu-cap em execução).",
        wraplength=wrap_length, justify="left", anchor="w",
    ).pack(fill="x", pady=(8, 0))

    # ---------------- tab: fonts ----------------
    font_tab = ttk.Frame(notebook, padding=14)
    notebook.add(font_tab, text="Fontes")

    ttk.Label(font_tab, text="Arquivo de fonte (.ttf ou .otf, ex.: Times New Roman):").pack(anchor="w")
    frow = tk.Frame(font_tab)
    frow.pack(fill="x", pady=(3, 10))
    tk.Entry(frow, textvariable=font_var).pack(side="left", fill="x", expand=True)

    def pick_font() -> None:
        selected = filedialog.askopenfilename(
            title=".ttfまたは.otfフォントを選択" if japanese() else "Selecione a fonte .ttf ou .otf",
            filetypes=[(("TTF/OTFフォント" if japanese() else "Fontes TTF/OTF"), "*.ttf *.otf"), (("すべてのファイル" if japanese() else "Todos os arquivos"), "*.*")],
        )
        if selected:
            font_var.set(selected)
            detected = font_family_from_file(Path(selected))
            if detected:
                family_var.set(detected)

    tk.Button(frow, text="Escolher…", command=pick_font).pack(side="left", padx=(8, 0))

    ttk.Label(font_tab, text="Nome da família a gravar nas preferências (detectado automaticamente):").pack(anchor="w")
    family_var_entry = tk.Entry(font_tab, textvariable=family_var)
    family_var_entry.pack(fill="x", pady=(3, 12))

    fbuttons = tk.Frame(font_tab)
    fbuttons.pack(fill="x", pady=(0, 8))
    tk.Button(
        fbuttons, text="Aplicar fonte ao Studio", height=2,
        command=lambda: action(lambda: (font_status_var.set(apply_font(prefix_or_error(), Path(font_var.get()), family_var.get().strip() or None)) or font_status_var.get())),
    ).pack(side="left", padx=(0, 8))
    tk.Button(
        fbuttons, text="Restaurar fontes originais", height=2,
        command=lambda: action(lambda: (font_status_var.set(restore_fonts(prefix_or_error())) or font_status_var.get())),
    ).pack(side="left")

    tk.Label(font_tab, textvariable=font_status_var, wraplength=wrap_length, justify="left", anchor="w",
             relief="groove", padx=8, pady=6).pack(fill="x", pady=(4, 8))
    tk.Label(
        font_tab,
        text="O NiceStudio substitui os arquivos BuilderSans, BuilderMono, BuilderExtended e FiraMono "
             "das pastas StudioFonts e content/fonts do Studio pela fonte escolhida e atualiza os QFont "
             "do GlobalSettings_13.xml. Os originais ficam guardados para restauração. Feche o Roblox Studio antes.",
        wraplength=wrap_length, justify="left", anchor="w",
    ).pack(fill="x", pady=(0, 0))

    # ---------------- status bar + close ----------------
    status = tk.Label(root, textvariable=status_var, wraplength=740, justify="left", anchor="w",
                      relief="groove", padx=10, pady=8)
    status.pack(fill="x", padx=16, pady=(0, 12))

    # ---------------- localization: Portuguese / Japanese ----------------
    translations = {
        "NiceStudio · Vinegar para Linux": "NiceStudio · Linux版 Vinegar",
        "Companheiro Linux: aplica temas e cores de scripts, limita a CPU do Studio a 20% e troca as fontes do Roblox Studio.": "Linux用コンパニオン：テーマとスクリプトの色を適用し、StudioのCPU使用率を20%に制限して、Roblox Studioのフォントを変更します。",
        "Idioma": "言語",
        "Tema e cores dos scripts": "テーマとスクリプトの色",
        "Iniciar Studio e CPU": "Studioの起動とCPU",
        "Fontes": "フォント",
        "Prefixo Wine do Vinegar (pasta prefixes/studio):": "VinegarのWineプレフィックス（prefixes/studioフォルダー）：",
        "Localizar…": "参照…",
        "Pacote de tema (.zip) exportado pelo NiceStudio:": "NiceStudioからエクスポートしたテーマパッケージ（.zip）：",
        "Selecionar…": "選択…",
        "Pacote NiceStudio": "NiceStudioパッケージ",
        "Todos os arquivos": "すべてのファイル",
        "Aplicar tema e cores dos scripts": "テーマとスクリプトの色を適用",
        "Restaurar backup": "バックアップを復元",
        "O pacote já inclui as cores do editor de scripts (Presets) e os temas escuro/claro. Feche o Roblox Studio antes de aplicar ou restaurar. Toolbox, Terrain, Asset Manager e notificações que dependem de módulos próprios podem manter as cores originais.": "パッケージにはスクリプトエディターの色（プリセット）とライト／ダークテーマが含まれています。適用または復元する前にRoblox Studioを終了してください。独自モジュールを使用するToolbox、Terrain、Asset Manager、通知には元の色が残る場合があります。",
        "Comando do Vinegar (opcional — deixe vazio para detectar automaticamente):": "Vinegarコマンド（任意 — 自動検出する場合は空欄）：",
        "Detectar": "検出",
        "Limitar o uso de CPU do Roblox Studio a": "Roblox StudioのCPU使用率を次の値に制限：",
        "% do total da máquina (recomendado: 20)": "%（マシン全体に対する割合、推奨：20）",
        "Ativar limite de CPU agora": "CPU制限を今すぐ有効化",
        "Parar limite de CPU": "CPU制限を停止",
        "Abrir Roblox Studio pelo Vinegar": "VinegarからRoblox Studioを起動",
        "O limite usa amostragem de /proc e pausas SIGSTOP/SIGCONT a cada 100 ms. Ele só vale enquanto este utilitário estiver aberto (ou com --cpu-cap em execução).": "この制限は/procを100ミリ秒ごとに監視し、SIGSTOP/SIGCONTでプロセスを一時停止します。このユーティリティまたは--cpu-capが実行中の間だけ有効です。",
        "Arquivo de fonte (.ttf ou .otf, ex.: Times New Roman):": "フォントファイル（.ttfまたは.otf、例：Times New Roman）：",
        "Escolher…": "フォントを選択…",
        "Fontes TTF/OTF": "TTF/OTFフォント",
        "Nome da família a gravar nas preferências (detectado automaticamente):": "設定に保存するフォントファミリー名（自動検出）：",
        "Aplicar fonte ao Studio": "Studioにフォントを適用",
        "Restaurar fontes originais": "元のフォントを復元",
        "O NiceStudio substitui os arquivos BuilderSans, BuilderMono, BuilderExtended e FiraMono das pastas StudioFonts e content/fonts do Studio pela fonte escolhida e atualiza os QFont do GlobalSettings_13.xml. Os originais ficam guardados para restauração. Feche o Roblox Studio antes.": "NiceStudioはStudioのStudioFontsおよびcontent/fonts内のBuilderSans、BuilderMono、BuilderExtended、FiraMonoを選択したフォントに置き換え、GlobalSettings_13.xmlのQFont設定を更新します。元のファイルは復元用に保存されます。操作前にRoblox Studioを終了してください。",
        "Selecione o pacote .zip exportado pelo NiceStudio.": "NiceStudioからエクスポートした.zipパッケージを選択してください。",
        "Limite de CPU inativo.": "CPU制限は無効です。",
        "Nenhuma fonte personalizada aplicada (prefixo do Vinegar não encontrado).": "カスタムフォントは適用されていません（Vinegarのプレフィックスが見つかりません）。",
        "Selecione a pasta prefixes/studio do Vinegar": "Vinegarのprefixes/studioフォルダーを選択",
        "Selecione o pacote exportado pelo NiceStudio": "NiceStudioからエクスポートしたパッケージを選択",
        "Selecione a fonte .ttf ou .otf": ".ttfまたは.otfフォントを選択",
        "Tkinter não está instalado. No Debian/Ubuntu instale com: sudo apt install python3-tk. Você também pode usar o modo de terminal (--help).": "Tkinterがインストールされていません。Debian/Ubuntuでは「sudo apt install python3-tk」を実行してください。ターミナルモード（--help）も使用できます。",
    }
    reverse_translations = {translated: original for original, translated in translations.items()}

    def japanese() -> bool:
        return language_var.get() == "日本語"

    def localized(value: str) -> str:
        if japanese():
            return translations.get(value, value)
        return reverse_translations.get(value, value)

    def walk_widgets(parent):
        for child in parent.winfo_children():
            yield child
            yield from walk_widgets(child)

    def apply_language(*_args) -> None:
        root.title(localized("NiceStudio · Vinegar para Linux"))
        for widget in walk_widgets(root):
            try:
                current = widget.cget("text")
                translated = localized(str(current))
                if translated != current:
                    widget.configure(text=translated)
            except Exception:
                pass
        for tab_id in notebook.tabs():
            try:
                current = notebook.tab(tab_id, "text")
                notebook.tab(tab_id, text=localized(str(current)))
            except Exception:
                pass
        if status_var.get() in ("Selecione o pacote .zip exportado pelo NiceStudio.", translations["Selecione o pacote .zip exportado pelo NiceStudio."]):
            status_var.set(localized("Selecione o pacote .zip exportado pelo NiceStudio."))
        if cap_status_var.get() in ("Limite de CPU inativo.", translations["Limite de CPU inativo."]):
            cap_status_var.set(localized("Limite de CPU inativo."))
        if font_status_var.get() in ("Nenhuma fonte personalizada aplicada (prefixo do Vinegar não encontrado).", translations["Nenhuma fonte personalizada aplicada (prefixo do Vinegar não encontrado)."]):
            font_status_var.set(localized("Nenhuma fonte personalizada aplicada (prefixo do Vinegar não encontrado)."))

    def on_language_changed(_event=None) -> None:
        persist()
        apply_language()

    language_choice.bind("<<ComboboxSelected>>", on_language_changed)
    apply_language()
    def on_close() -> None:
        persist()
        stop = cap_state.get("stop")
        thread = cap_state.get("thread")
        if stop is not None:
            stop.set()
        if thread is not None and thread.is_alive():
            thread.join(timeout=1.5)
        root.destroy()

    root.protocol("WM_DELETE_WINDOW", on_close)
    root.mainloop()


# --------------------------------------------------------------------------- entry point


def main() -> int:
    parser = argparse.ArgumentParser(description="NiceStudio companion for Roblox Studio via Vinegar on Linux")
    parser.add_argument("--prefix", type=Path, help="Wine prefix path (default: auto-detect Vinegar)")
    parser.add_argument("--package", type=Path, help="NiceStudio Vinegar .zip package")
    parser.add_argument("--apply", action="store_true", help="Apply a package (theme + script colors)")
    parser.add_argument("--restore", action="store_true", help="Restore the saved theme backup")
    parser.add_argument("--launch", action="store_true", help="Launch Studio through Vinegar")
    parser.add_argument("--gui", action="store_true", help="Open the graphical interface")
    parser.add_argument("--vinegar-command", help="Comando personalizado do Vinegar (ex.: 'flatpak run org.vinegarhq.Vinegar')")
    parser.add_argument("--detect-vinegar", action="store_true", help="Mostra os lançadores do Vinegar encontrados e sai")
    parser.add_argument("--cpu-cap", action="store_true", help="Mantém o limite de CPU do Studio ativo até Ctrl+C")
    parser.add_argument("--cpu-limit", type=float, default=None, help="Limite de CPU em %% do total da máquina (padrão 20)")
    parser.add_argument("--font", type=Path, help="Arquivo .ttf/.otf para aplicar como fonte do Roblox Studio")
    parser.add_argument("--font-family", help="Nome da família de fonte para o GlobalSettings_13.xml (detectado se omitido)")
    parser.add_argument("--restore-fonts", action="store_true", help="Restaura os arquivos de fonte originais do Studio")
    args = parser.parse_args()

    try:
        if args.detect_vinegar:
            print(describe_launchers())
            return 0
        if args.vinegar_command:
            save_config({"VinegarCommand": args.vinegar_command})
        if args.cpu_cap:
            configured = load_config().get("CpuLimitPercent")
            limit = args.cpu_limit if args.cpu_limit is not None else parse_limit(configured if configured is not None else CPU_LIMIT_DEFAULT)
            print(f"Aplicando limite de {limit:.0f}% de CPU ao Roblox Studio. Pressione Ctrl+C para parar.", flush=True)
            try:
                cpu_cap_loop(limit_percent=limit, report=_print_cpu_report)
            except KeyboardInterrupt:
                print("Limite de CPU encerrado.", flush=True)
            return 0
        if args.gui or not (args.apply or args.restore or args.launch or args.font or args.restore_fonts):
            gui()
            return 0
        prefix = args.prefix or detect_prefix()
        if args.apply:
            if not args.package:
                raise NiceStudioError("Use --package caminho/do/pacote.zip junto com --apply.")
            print(apply_package(args.package, _require_prefix(prefix)))
        if args.restore:
            print(restore(_require_prefix(prefix)))
        if args.font:
            print(apply_font(_require_prefix(prefix), args.font, args.font_family))
        if args.restore_fonts:
            print(restore_fonts(_require_prefix(prefix)))
        if args.launch:
            print(launch_studio(args.vinegar_command))
        return 0
    except NiceStudioError as exc:
        print(f"Erro: {exc}", file=sys.stderr)
        return 2
    except Exception as exc:
        print(f"Falha inesperada: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
