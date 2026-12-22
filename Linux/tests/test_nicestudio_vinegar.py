from __future__ import annotations

import importlib.util
import json
import os
import stat
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest import mock

MODULE_PATH = Path(__file__).resolve().parents[1] / "nicestudio_vinegar.py"
SPEC = importlib.util.spec_from_file_location("nicestudio_vinegar_under_test", MODULE_PATH)
assert SPEC is not None and SPEC.loader is not None
nicestudio = importlib.util.module_from_spec(SPEC)
import sys
sys.modules[SPEC.name] = nicestudio
SPEC.loader.exec_module(nicestudio)


class LinuxCompanionTests(unittest.TestCase):
    def test_parse_limit_clamps_and_accepts_decimal_comma(self) -> None:
        self.assertEqual(nicestudio.parse_limit("12,5"), 12.5)
        self.assertEqual(nicestudio.parse_limit("-10"), 1.0)
        self.assertEqual(nicestudio.parse_limit("150"), 100.0)
        self.assertEqual(nicestudio.parse_limit("nan"), 20.0)
        self.assertEqual(nicestudio.parse_limit("invalid", 35.0), 35.0)

    def test_xdg_paths_ignore_empty_and_relative_overrides(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            home = Path(temp)
            with mock.patch.dict(os.environ, {"XDG_CONFIG_HOME": "", "XDG_STATE_HOME": "relative"}, clear=False):
                self.assertEqual(nicestudio.config_path(), Path.home() / ".config" / "nicestudio-vinegar" / "config.json")
                self.assertEqual(nicestudio._xdg_dir("XDG_STATE_HOME", home / ".local" / "state"), home / ".local" / "state")
            custom = home / "xdg-config"
            with mock.patch.dict(os.environ, {"XDG_CONFIG_HOME": str(custom)}, clear=False):
                self.assertEqual(nicestudio.config_path(), custom / "nicestudio-vinegar" / "config.json")

    def test_proc_stat_parser_handles_spaces_and_parentheses_in_process_name(self) -> None:
        fields = ["R", "1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "21", "4"]
        raw = "42 (Roblox Studio (Beta)) " + " ".join(fields)
        self.assertEqual(nicestudio._parse_proc_stat(raw), (25, "R"))
        self.assertIsNone(nicestudio._parse_proc_stat("not a proc stat"))

    def test_cpu_monitor_never_throttles_on_invalid_system_sample(self) -> None:
        self.assertFalse(nicestudio._should_throttle(0, 500, 0))
        self.assertFalse(nicestudio._should_throttle(-1, 500, 0))
        self.assertFalse(nicestudio._should_throttle(100, 10, 20))
        self.assertTrue(nicestudio._should_throttle(100, 25, 20))

    def test_cpu_monitor_does_not_take_over_already_stopped_processes(self) -> None:
        self.assertFalse(nicestudio._process_can_be_stopped("T"))
        self.assertFalse(nicestudio._process_can_be_stopped("t"))
        self.assertFalse(nicestudio._process_can_be_stopped("Z"))
        self.assertTrue(nicestudio._process_can_be_stopped("R"))
        self.assertTrue(nicestudio._process_can_be_stopped("S"))

    def test_atomic_write_preserves_existing_permissions(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            target = Path(temp) / "sample.font"
            target.write_bytes(b"old")
            target.chmod(0o644)
            nicestudio.atomic_write(target, b"new")
            self.assertEqual(target.read_bytes(), b"new")
            self.assertEqual(stat.S_IMODE(target.stat().st_mode), 0o644)

    def test_find_occurrences_checks_across_eight_megabyte_boundary(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            target = Path(temp) / "large.bin"
            boundary = 8 * 1024 * 1024
            target.write_bytes(b"a" * (boundary - 2) + b"xyz" + b"z" * 10 + b"xyz")
            self.assertEqual(nicestudio.find_occurrences(target, b"xyz"), [boundary - 2, boundary + 11])

    def test_newest_ignores_missing_candidates(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            older = Path(temp) / "older.exe"
            newer = Path(temp) / "newer.exe"
            missing = Path(temp) / "removed.exe"
            older.write_bytes(b"1")
            newer.write_bytes(b"2")
            os.utime(older, (100, 100))
            os.utime(newer, (200, 200))
            self.assertEqual(nicestudio._newest([missing, older, newer]), newer)

    def test_window_size_adapts_to_small_and_large_screens(self) -> None:
        self.assertEqual(nicestudio._window_size(800, 600), (760, 520))
        self.assertEqual(nicestudio._window_size(1920, 1080), (780, 660))

    def test_qfont_replacement_keeps_other_font_attributes(self) -> None:
        xml = '<QFont name="Studio">BuilderSans,10,-1,5,50,0,0,0,0,0</QFont>'
        updated = nicestudio._replace_qfont_family(xml, "Noto Sans")
        self.assertIn("Noto Sans,10,-1,5,50,0,0,0,0,0", updated)
        self.assertEqual(nicestudio._replace_qfont_family(updated, "Noto Sans"), updated)

    def test_read_package_accepts_valid_nicestudio_archive(self) -> None:
        theme = json.dumps({"Colors": []}).encode("utf-8")
        metadata = json.dumps({"Format": nicestudio.PACKAGE_FORMAT}).encode("utf-8")
        with tempfile.TemporaryDirectory() as temp:
            package = Path(temp) / "theme.zip"
            with zipfile.ZipFile(package, "w") as archive:
                archive.writestr("metadata.json", metadata)
                for name in nicestudio.THEME_FILES:
                    archive.writestr(name, theme)
            self.assertEqual(set(nicestudio.read_package(package)), set(nicestudio.THEME_FILES))

    def test_restore_fonts_rejects_manifest_path_traversal_and_keeps_backup(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            base = Path(temp)
            prefix = base / "prefix"
            version = base / "version"
            state_dir = base / "state"
            backup_dir = state_dir / "fonts-backup"
            backup_dir.mkdir(parents=True)
            version.mkdir()
            manifest = backup_dir / "manifest.json"
            manifest.write_text(json.dumps({"Format": "NiceStudioVinegarFonts/1", "files": ["../outside.ttf"], "global_settings": []}), encoding="utf-8")
            with (
                mock.patch.object(nicestudio, "running_studio", return_value=False),
                mock.patch.object(nicestudio, "locate_studio", return_value=(base / "RobloxStudioBeta.exe", version)),
                mock.patch.object(nicestudio, "state_path", return_value=state_dir / "state.json"),
            ):
                with self.assertRaises(nicestudio.NiceStudioError):
                    nicestudio.restore_fonts(prefix)
            self.assertTrue(manifest.is_file())

    def test_restore_fonts_does_not_delete_incomplete_backup(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            base = Path(temp)
            prefix = base / "prefix"
            version = base / "version"
            state_dir = base / "state"
            backup_dir = state_dir / "fonts-backup"
            (backup_dir / "version" / "StudioFonts").mkdir(parents=True)
            version.mkdir()
            manifest = backup_dir / "manifest.json"
            manifest.write_text(json.dumps({"Format": "NiceStudioVinegarFonts/1", "files": ["StudioFonts/missing.ttf"], "global_settings": []}), encoding="utf-8")
            with (
                mock.patch.object(nicestudio, "running_studio", return_value=False),
                mock.patch.object(nicestudio, "locate_studio", return_value=(base / "RobloxStudioBeta.exe", version)),
                mock.patch.object(nicestudio, "state_path", return_value=state_dir / "state.json"),
            ):
                with self.assertRaises(nicestudio.NiceStudioError):
                    nicestudio.restore_fonts(prefix)
            self.assertTrue(manifest.is_file())



    def test_invalid_font_manifest_is_rejected_and_preserved(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            manifest = Path(temp) / "manifest.json"
            manifest.write_text("{broken json", encoding="utf-8")
            with self.assertRaises(nicestudio.NiceStudioError):
                nicestudio._load_font_manifest(manifest)
            self.assertEqual(manifest.read_text(encoding="utf-8"), "{broken json")

    def test_font_manifest_rejects_invalid_file_lists(self) -> None:
        with tempfile.TemporaryDirectory() as temp:
            manifest = Path(temp) / "manifest.json"
            manifest.write_text(
                json.dumps({"Format": "NiceStudioVinegarFonts/1", "files": "../outside", "global_settings": []}),
                encoding="utf-8",
            )
            with self.assertRaises(nicestudio.NiceStudioError):
                nicestudio._load_font_manifest(manifest)

if __name__ == "__main__":
    unittest.main(verbosity=2)
