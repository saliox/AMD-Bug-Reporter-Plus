"""Build the portable program and Debian package with no third-party build tools."""
import gzip
from io import BytesIO
from pathlib import Path, PurePosixPath
import tarfile
import zipfile

from amd_bug_reporter import BRAND, VERSION
from amd_bug_reporter.i18n import CODES

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "bin" / "linux"
STEM = "AMD-Bug-Reporter-Plus-Linux"
COMMAND = "amd-bug-reporter-plus"


def portable():
    files = {"__main__.py": b"from amd_bug_reporter.main import main\nraise SystemExit(main())\n",
             "VERSION": VERSION.encode("ascii")}
    for name in ("__init__.py", "main.py", "monitor.py", "desktop.py", "i18n.py", "updates.py", "messages.txt"):
        files["amd_bug_reporter/" + name] = (ROOT / "linux/amd_bug_reporter" / name).read_bytes()
    for name in ["LICENSE", "docs/icone.png", "linux/public.pem"] + [f"lang/{code}.txt" for code in CODES]:
        files["amd_bug_reporter/" + name] = (ROOT / name).read_bytes()
    target = BytesIO()
    target.write(b"#!/usr/bin/python3\n")
    with zipfile.ZipFile(target, "w") as archive:
        for path, data in sorted(files.items()):
            info = zipfile.ZipInfo(path)
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            archive.writestr(info, data if path.endswith(".png") else data.replace(b"\r\n", b"\n"))
    return target.getvalue()


def tar(entries):
    data = BytesIO()
    with tarfile.open(fileobj=data, mode="w", format=tarfile.GNU_FORMAT) as out:
        directories = {p for name, _, _ in entries for p in PurePosixPath(name).parents}
        for directory in sorted(directories, key=lambda p: (len(p.parts), str(p))):
            folder = tarfile.TarInfo("./" if not directory.parts else f"./{directory}/")
            folder.type = tarfile.DIRTYPE
            folder.mode = 0o755
            folder.uname = folder.gname = "root"
            out.addfile(folder)
        for name, mode, body in entries:
            info = tarfile.TarInfo("./" + name)
            info.size, info.mode = len(body), mode
            info.uname = info.gname = "root"
            out.addfile(info, BytesIO(body))
    packed = BytesIO()
    with gzip.GzipFile(fileobj=packed, mode="wb", mtime=0, compresslevel=0) as target:
        target.write(data.getvalue())
    return packed.getvalue()


def member(name, content):
    header = f"{name+'/':<16}{0:<12}{0:<6}{0:<6}{'100644':<8}{len(content):<10}" + chr(96) + "\n"
    return header.encode("ascii") + content + (b"\n" if len(content) % 2 else b"")


def deb(application):
    control = f"""Package: {COMMAND}
Version: {VERSION}
Architecture: all
Section: utils
Priority: optional
Maintainer: saliox <84040849+saliox@users.noreply.github.com>
Depends: python3 (>= 3.10), python3-gi, gir1.2-gtk-3.0, systemd
Recommends: gir1.2-ayatanaappindicator3-0.1
Homepage: https://github.com/saliox/AMD-Bug-Reporter-Plus
Description: Independent AMDGPU crash reporting assistant
 Groups related AMDGPU kernel events into a local report for manual review.
"""
    entry = f"""[Desktop Entry]
Type=Application
Name={BRAND}
Comment=Review AMDGPU driver incidents and copy a report
Exec=/usr/bin/{COMMAND}
Icon={COMMAND}
Terminal=false
Categories=System;Utility;
StartupNotify=true
"""
    contents = [(f"usr/bin/{COMMAND}", 0o755, application),
                (f"usr/share/applications/{COMMAND}.desktop", 0o644, entry.encode()),
                (f"usr/share/pixmaps/{COMMAND}.png", 0o644, (ROOT / "docs/icone.png").read_bytes()),
                (f"usr/share/doc/{COMMAND}/copyright", 0o644, (ROOT / "LICENSE").read_bytes())]
    return (b"!<arch>\n" + member("debian-binary", b"2.0\n") +
            member("control.tar.gz", tar([("control", 0o644, control.encode())])) +
            member("data.tar.gz", tar(contents)))


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    data = portable()
    app = OUT / (STEM + ".pyz")
    app.write_bytes(data)
    app.chmod(0o755)
    (OUT / (STEM + ".deb")).write_bytes(deb(data))
    print(BRAND, VERSION)
