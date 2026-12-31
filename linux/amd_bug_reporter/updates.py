"""Only the portable build can replace itself. Never request elevation."""
import io
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
from urllib.parse import urlparse
import urllib.request
import zipfile

from . import REPO, VERSION
from .i18n import asset

API = "https://api.github.com/repos/saliox/AMD-Bug-Reporter-Plus/releases/latest"
FILE = "AMD-Bug-Reporter-Plus-Linux.pyz"
OPENSSL = "/usr/bin/openssl"
HOSTS = {"api.github.com", "github.com", "release-assets.githubusercontent.com",
         "objects.githubusercontent.com", "github-releases.githubusercontent.com"}


def eligible(path):
    return (path.suffix == ".pyz" and not path.is_symlink() and path.is_file()
            and hasattr(os, "getuid") and os.getuid() != 0 and path.stat().st_uid == os.getuid()
            and os.access(path.parent, os.W_OK) and Path(OPENSSL).is_file())


def check_url(url):
    parsed = urlparse(url)
    if parsed.scheme != "https" or parsed.netloc not in HOSTS:
        raise ValueError("Unexpected release URL")


class Redirects(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        check_url(newurl)
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def fetch(url, limit):
    check_url(url)
    request = urllib.request.Request(url, headers={"User-Agent": "AMD-Bug-Reporter-Plus"})
    with urllib.request.build_opener(Redirects()).open(request, timeout=15) as result:
        if result.status != 200:
            raise OSError("Download incomplete")
        data = result.read(limit + 1)
        if len(data) > limit or not data:
            raise ValueError("Invalid size")
        return data


def verify(data, signature, openssl=OPENSSL):
    if len(signature) != 384:
        raise ValueError("Missing signature")
    with tempfile.TemporaryDirectory() as tmp:
        key, sig = Path(tmp) / "key.pem", Path(tmp) / "release.sig"
        key.write_bytes(asset("linux/public.pem"))
        sig.write_bytes(signature)
        subprocess.run([openssl, "dgst", "-sha256", "-verify", str(key), "-signature", str(sig)],
                       input=data, capture_output=True, check=True, timeout=10)


def candidate(get=fetch, current=VERSION, verify_signature=verify):
    record = json.loads(get(API, 524288))
    if record["draft"] is not False or record["prerelease"] is not False:
        return None
    tag = record["tag_name"]
    if not re.fullmatch(r"v(?:0|[1-9]\d{0,4})(?:\.(?:0|[1-9]\d{0,4})){2}", tag, re.ASCII):
        raise ValueError("Invalid release")
    version = tag[1:]
    if tuple(map(int, version.split("."))) <= tuple(map(int, current.split("."))):
        return None
    url = f"{REPO}/releases/download/{tag}/{FILE}"
    signature = get(url + ".sig", 512)
    data = get(url, 4 * 1024 * 1024)
    verify_signature(data, signature)
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        if archive.getinfo("VERSION").file_size > 32 or archive.read("VERSION") != version.encode():
            raise ValueError("Unexpected program version")
    return version, data, signature


def install(path, package):
    if not eligible(path):
        raise PermissionError
    version, data, signature = package
    verify(data, signature)
    # Check the signed program without loading the user profile or starting a monitor.
    with tempfile.TemporaryDirectory(dir=path.parent) as tmp:
        trial = Path(tmp) / FILE
        with trial.open("xb") as file:
            file.write(data)
            file.flush()
            os.fsync(file.fileno())
        trial.chmod(path.stat().st_mode & 0o755)
        def check_startup(candidate):
            result = subprocess.run([sys.executable, "-I", str(candidate), "--self-test"],
                                    check=True, capture_output=True, timeout=15)
            if result.stdout.strip() != version.encode("ascii"):
                raise ValueError("Startup check failed")

        check_startup(trial)
        descriptor, backup_name = tempfile.mkstemp(dir=path.parent, prefix=path.name + ".", suffix=".backup")
        os.close(descriptor)
        previous = Path(backup_name)
        try:
            shutil.copy2(path, previous)
            os.replace(trial, path)
        except Exception:
            previous.unlink(missing_ok=True)
            raise
        try:
            check_startup(path)
        except Exception:
            try:
                os.replace(previous, path)
            except Exception as rollback_error:
                raise RuntimeError(f"Update failed; previous file preserved at {previous}") from rollback_error
            raise
        else:
            previous.unlink(missing_ok=True)
