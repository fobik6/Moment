import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import cloud_auth
import perf_guard
import platform_support as desktop


class DesktopTests(unittest.TestCase):
    @patch("sys.platform", "darwin")
    @patch("subprocess.check_output")
    def test_pmset(self, run):
        run.return_value = b"Now drawing from 'Battery Power'"
        self.assertTrue(perf_guard._read_battery())
        run.return_value = b"Now drawing from 'AC Power'"
        self.assertFalse(perf_guard._read_battery())
        run.side_effect = FileNotFoundError
        with patch.object(perf_guard, "_power_check", 0), patch.object(perf_guard, "_battery"):
            self.assertFalse(perf_guard.on_battery())

    @patch("sys.platform", "linux")
    def test_power_supply(self):
        with patch.object(Path, "glob", return_value=[Path("status")]), patch.object(
                Path, "read_text", side_effect=["Discharging", "Charging", OSError()]):
            self.assertTrue(perf_guard._read_battery())
            self.assertFalse(perf_guard._read_battery())
            self.assertFalse(perf_guard._read_battery())

    def test_linux_no_plaintext_fallback(self):
        with tempfile.TemporaryDirectory() as tmp, patch("sys.platform", "linux"), patch.dict(
                os.environ, XDG_CONFIG_HOME=tmp), patch("subprocess.run", side_effect=FileNotFoundError):
            with self.assertRaises(RuntimeError):
                cloud_auth.store(tmp, "webdav", {"url": "https://example.org"})
            path = cloud_auth._path(tmp, "webdav")
            self.assertTrue(path.is_relative_to(tmp))
            self.assertFalse(path.exists())
            path.write_bytes(b'{"access":"old"}')
            with self.assertRaises(RuntimeError):
                cloud_auth._read(path)
            cloud_auth.store(tmp, "webdav", None)
            self.assertFalse(path.exists())

    @patch("sys.platform", "darwin")
    @patch("subprocess.run")
    def test_keychain(self, run):
        cloud_auth._keyring(Path("library/app.credential"), "write", b"secret")
        self.assertEqual(run.call_args.args[0], ["security", "-i"])
        self.assertTrue(run.call_args.kwargs["input"].endswith(b"\n"))
        run.return_value.stdout = b"c2VjcmV0"
        self.assertEqual(cloud_auth._keyring(Path("library/app.credential"), "read"), b"secret")

    @patch("subprocess.Popen")
    def test_open(self, launch):
        file = Path(__file__).resolve()
        with patch("sys.platform", "darwin"):
            desktop.open_target(file, True)
            launch.assert_called_with(["open", "-R", str(file)])
        with patch("sys.platform", "linux"):
            desktop.open_target(file, True)
            launch.assert_called_with(["xdg-open", str(file.parent)])
            desktop.open_target("https://example.org")
            launch.assert_called_with(["xdg-open", "https://example.org"])
        with patch("sys.platform", "win32"), patch("os.startfile", create=True) as start:
            desktop.open_target(file)
            start.assert_called_once_with(str(file))

    def test_paths(self):
        home = Path.home()
        with patch("sys.platform", "darwin"):
            self.assertEqual(desktop.data_dir(), home / "Library/Application Support/Moment")
        with patch("sys.platform", "linux"), patch.dict(os.environ, XDG_DATA_HOME=str(home)):
            self.assertEqual(desktop.data_dir(), home / "moment")
        with patch("sys.platform", "win32"):
            self.assertEqual(desktop.library_base(), home / "Documents/Moment")
