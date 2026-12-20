"""Build the platform-native sidecar before running electron-builder."""
import os
import shutil
from importlib.metadata import distribution
from pathlib import Path
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parents[1]
base = root / "services/python-worker"
dest = root / "apps/desktop/worker"
env = os.environ.copy()
if os.name == "nt":
    env["PATH"] = str(Path(sys.base_prefix) / "Library" / "bin") + os.pathsep + env["PATH"]
with tempfile.TemporaryDirectory() as tmp:
    args = [sys.executable, "-m", "PyInstaller", "--noconfirm", "--onedir",
            "--name", "MomentWorker", "--log-level", "ERROR", "--specpath", tmp,
            "--workpath", tmp, "--distpath", str(dest), "--collect-data", "cv2",
            "--add-data", str(base / "FSRCNN_x2.pb") + ":."]
    for module in ("matplotlib","tkinter","scipy","pandas","torch","IPython","tensorflow","sklearn","numba","jupyter","PyQt5","PySide6"):
        args.extend(["--exclude-module",module])
    subprocess.run([*args,str(base / "local_server.py")], check=True, env=env)

# Keep redistributable notices next to the application, outside the executable.
notices = dest / "licenses"
notices.mkdir(parents=True, exist_ok=True)
for file in (root / "LICENSE", base / "FSRCNN-source.txt", base / "FSRCNN-LICENSE.txt"):
    shutil.copy2(file, notices)
python_license = next((f for f in (Path(sys.base_prefix)/"LICENSE.txt",
    Path(os.__file__).parent/"LICENSE.txt", Path(sys.base_prefix)/"LICENSE") if f.is_file()), None)
if not python_license:
    raise FileNotFoundError("Python LICENSE.txt missing from build environment")
shutil.copy2(python_license, notices/"Python-LICENSE.txt")
for package in ("numpy", "Pillow", "opencv-contrib-python-headless", "requests",
                "certifi", "charset-normalizer", "idna", "urllib3", "defusedxml", "pyinstaller"):
    dist = distribution(package)
    found = False
    for file in dist.files or ():
        if file.name.lower().startswith(("license", "copying", "notice")) and ".." not in file.parts:
            out = notices / package / file
            out.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(dist.locate_file(file), out)
            found = True
    if not found:
        raise FileNotFoundError(f"License missing for {package}")
