import argparse
from pathlib import Path
import sys
import time

from . import BRAND, VERSION
from .i18n import CODES, catalog, translations
from .monitor import DAY, History, JournalError, demo_events, group, read_journal, report


def main():
    parser = argparse.ArgumentParser(prog=BRAND)
    parser.add_argument("--version", action="version", version=BRAND + " " + VERSION)
    parser.add_argument("--demo", action="store_true", help="Use only sample incidents, offline")
    parser.add_argument("--once", action="store_true", help="Print reports once, without saving anything")
    parser.add_argument("--self-test", action="store_true", help="Check resources without reading the journal")
    args = parser.parse_args()
    if args.self_test:
        for code in CODES:
            if catalog(code).keys() != catalog("en").keys():
                return 1
        if not args.once:
            from .desktop import Dashboard
        print(VERSION)
        return 0
    if args.once:
        t = translations("")
        try:
            rows, partial = (demo_events(), False) if args.demo else read_journal(time.time() - 7 * DAY)
        except JournalError:
            print(t("journalError"), file=sys.stderr)
            return 2
        if partial:
            print(t("partialLinux"), file=sys.stderr)
        print("\n\n".join(report(incident, t) for incident in group(rows)) or t("empty"))
        return 0
    try:
        from .desktop import run
    except (ImportError, ValueError):
        print("GTK 3 and PyGObject are required. On Debian/Ubuntu install python3-gi and gir1.2-gtk-3.0.", file=sys.stderr)
        return 1
    return run(args.demo, Path(sys.argv[0]).absolute())
