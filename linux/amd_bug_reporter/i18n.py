from functools import lru_cache
import os
from pathlib import Path
import pkgutil

from . import BRAND

CODES = ("en", "fr", "de", "es", "it", "pt", "nl", "pl", "ru", "ja", "ko", "zh-Hans", "zh-Hant")


def asset(name):
    if Path(__file__).is_file():
        source = Path(__file__).resolve().parents[2]
        return (Path(__file__).with_name(name) if name == "messages.txt" else source / name).read_bytes()
    return pkgutil.get_data("amd_bug_reporter", name)


def detect(env=None):
    env = os.environ if env is None else env
    for key in ("LANGUAGE", "LC_ALL", "LC_MESSAGES", "LANG"):
        for value in env.get(key, "").split(":"):
            parts = value.split(".")[0].split("@")[0].replace("_", "-").lower().split("-")
            if parts[0] == "zh":
                if "hans" in parts:
                    return "zh-Hans"
                return "zh-Hant" if set(parts) & {"tw", "hk", "mo", "hant"} else "zh-Hans"
            if parts[0] in CODES:
                return parts[0]
            if parts[0] in ("c", "posix"):
                return "en"
    return "en"


@lru_cache(maxsize=13)
def catalog(code):
    rows = asset(f"lang/{code}.txt").decode("utf-8-sig").splitlines()
    result = dict(line.split("=", 1) for line in rows if "=" in line)
    extra = asset("messages.txt").decode("utf-8").splitlines()
    column = extra[0].split("|").index(code)
    for line in extra[1:]:
        cells = line.split("|")
        result[cells[0]] = cells[column]
    return result


def translations(code):
    texts = catalog(code if code in CODES else detect())
    return lambda key, *args: texts[key].format(*args)
