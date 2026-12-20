"""Check the extracted desktop layout on all three native builders."""
from pathlib import Path
import sys

dist = Path(sys.argv[1])
roots = [p.parent.parent for p in dist.rglob("worker/MomentWorker*")
         if p.name in ("MomentWorker", "MomentWorker.exe") and p.is_file()
         and p.parent.parent.name.lower() == "resources"]
if not roots:
    raise SystemExit("No bundled MomentWorker found")
for root in roots:
    for rel in ("app.asar", "web/index.html", "build/icon.png", "licenses/LICENSE",
                "licenses/FSRCNN-LICENSE.txt", "licenses/FSRCNN-source.txt",
                "licenses/Python-LICENSE.txt", "licenses/THIRD-PARTY-NOTICES.md"):
        file = root / rel
        if not file.is_file() or not file.stat().st_size:
            raise SystemExit(f"Missing resource: {file}")
    for name in ("numpy", "Pillow", "opencv-contrib-python-headless", "requests",
                 "certifi", "charset-normalizer", "idna", "urllib3", "defusedxml", "pyinstaller"):
        folder = root / "licenses" / name
        if not any(f.is_file() and f.stat().st_size for f in folder.rglob("*")):
            raise SystemExit(f"Missing license: {name}")
    print(f"Verified {root}")
