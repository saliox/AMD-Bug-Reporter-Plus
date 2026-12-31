"""Read the kernel journal. Keep only dates, categories and grouping keys."""
from __future__ import annotations

from collections import Counter, defaultdict
import hashlib
import json
import os
import re
import subprocess
import time
from dataclasses import dataclass
from datetime import datetime
from pathlib import Path
from tempfile import NamedTemporaryFile

WINDOW = 30 * 1_000_000
DAY = 86400
LIMIT = 5000
KINDS = ("resetFailed", "timeout", "memoryFault", "reset", "firmware", "initFailed",
         "driverTimeout", "failure", "restored")
# Accept kernel driver prefixes, never the name of a userspace process in a message.
PREFIX = re.compile(
    r"^(?:\[\s*\d+(?:\.\d+)?\]\s*)?(?:amdgpu(?:\s+(?P<pci>[\da-f]{4}:[\da-f]{2}:[\da-f]{2}\.[0-7]))?:?\s"
    r"|\[drm:(?:amdgpu_\w+|[^\]]{1,100}\[amdgpu\])\]|\[drm\]\s+amdgpu\b)", re.I)
QUEUE = re.compile(r"\bring\s+(gfx|comp|compute|sdma|vcn|uvd|vce|mes|kiq|jpeg|page)\w*(?:\.\d+)*\s+(?:timeout|timed out)", re.I)


def classify(message):
    prefix = PREFIX.match(message)
    if not prefix:
        return None
    s = message.lower()
    queue = QUEUE.search(s)
    if re.search(r"\bring\s+[\w.-]+\s+(?:timeout|timed out)\b", s) or "amdgpu_job_timedout" in s:
        kind = "timeout"
    elif "page fault" in s or "vm_l2_protection_fault" in s or "gpuvm fault" in s:
        kind = "memoryFault"
    elif re.search(r"(?:gpu|asic|ring) reset.*(?:fail|timeout|error)|failed to reset (?:gpu|asic)", s):
        kind = "resetFailed"
    elif result := re.search(r"gpu reset end with ret\s*=\s*(-?\d+)\b", s):
        kind = "restored" if result[1] == "0" else "resetFailed"
    elif "trying to resume" in s and "gpu reset" in s:
        kind = "reset"
    elif re.search(r"gpu reset(?:\(\d+\))? (?:succeeded|successful|completed)\b|gpu recovery succeeded", s):
        kind = "restored"
    elif re.search(r"gpu reset (?:begin|start|required)|gpu hang\b|gpu recovery begin", s):
        kind = "reset"
    elif ("firmware" in s or "ucode" in s) and re.search(r"failed|missing|error|not found", s):
        kind = "firmware"
    elif re.search(r"(?:fatal error during gpu init|failed to init|(?:hw|sw|ip)_init.*failed|probe .*failed)", s):
        kind = "initFailed"
    elif re.search(r"timed out|(?:smu|mes|psp|fence).{0,80}\btimeout\b", s):
        kind = "driverTimeout"
    elif "*error*" in s or re.search(r"\b(?:fatal error|uncorrectable error|gpu fault)\b", s):
        kind = "failure"
    else:
        return None
    return kind, (queue[1].lower() if queue else ""), (prefix["pci"] or "").lower()


def short_id(value):
    return hashlib.sha256(value.encode()).hexdigest()[:16] if value else ""


@dataclass(frozen=True, order=True)
class Event:
    us: int
    boot: str
    device: str
    kind: str
    queue: str

    def valid(self):
        return (type(self.us) is int and 0 < self.us < 4102444800000000
                and all(isinstance(v, str) for v in (self.boot, self.device, self.kind, self.queue))
                and re.fullmatch("[0-9a-f]{16}", self.boot)
                and (not self.device or re.fullmatch("[0-9a-f]{16}", self.device))
                and self.kind in KINDS and self.queue in
                ("", "gfx", "comp", "compute", "sdma", "vcn", "uvd", "vce", "mes", "kiq", "jpeg", "page"))


def decode(raw):
    try:
        record = json.loads(raw)
        if record.get("_TRANSPORT") != "kernel":
            return None
        message = record["MESSAGE"]
        if not isinstance(message, str) or len(message) > 8192:
            return None
        found = classify(message.strip())
        if found:
            kind, queue, device = found
            event = Event(int(record["__REALTIME_TIMESTAMP"]), short_id(record["_BOOT_ID"]),
                          short_id(device), kind, queue)
            if event.valid():
                return event
    except (ValueError, KeyError, TypeError, AttributeError, OverflowError):
        pass
    return None


def chronological(events):
    # For equal wall-clock timestamps, show the symptom before its outcome.
    phase = {"reset": 1, "resetFailed": 2, "restored": 3}
    return sorted(set(events), key=lambda e: (e.us, e.boot, phase.get(e.kind, 0), e.device, e.kind, e.queue))


def group(events):
    # A reset and its completion belong to one incident. Never merge across boots
    # or two named GPUs. Leave an ambiguous, unnumbered record separate.
    result = []
    active = {}
    rows = chronological(events)
    # Look both ways before assigning an unnumbered line. A second GPU
    # can appear later in the same time window.
    nearby = defaultdict(Counter)
    left = right = 0
    for e in rows:
        while right < len(rows) and rows[right].us <= e.us + WINDOW:
            row = rows[right]
            if row.device:
                nearby[row.boot][row.device] += 1
            right += 1
        while rows[left].us < e.us - WINDOW:
            row = rows[left]
            if row.device:
                devices = nearby[row.boot]
                devices[row.device] -= 1
                if not devices[row.device]:
                    del devices[row.device]
            left += 1
        active = {k: v for k, v in active.items() if e.us - v[0].us <= WINDOW and k[0] == e.boot}
        choices = nearby[e.boot]
        key = (e.boot, e.device or (next(iter(choices)) if len(choices) == 1 else ""))
        if key not in active or (active[key][-1].kind == "restored" and e.kind not in ("restored", "resetFailed")):
            active[key] = []
            result.append(active[key])
        active[key].append(e)
    return list(reversed(result))


def primary(incident):
    return min((e.kind for e in incident), key=KINDS.index)


def report(incident, tr):
    first = datetime.fromtimestamp(incident[0].us / 1e6).astimezone()
    lines = ["Linux · AMDGPU", first.isoformat(sep=" ", timespec="seconds"), ""]
    for event in incident:
        stamp = datetime.fromtimestamp(event.us / 1e6).strftime("%H:%M:%S")
        label = tr(event.kind) + (" · " + event.queue.upper() if event.queue else "")
        lines.append(f"{stamp}   {label}")
    return "\n".join(lines + ["", tr("cause")])


class JournalError(Exception):
    pass


def read_journal(since, run=subprocess.run):
    common = ["journalctl", "--system", "--no-pager", "--output=json", "_TRANSPORT=kernel"]

    def invoke(options):
        try:
            p = run(common + options, capture_output=True, timeout=16,
                    env=dict(os.environ, LC_ALL="C", SYSTEMD_COLORS="0"))
        except (OSError, subprocess.SubprocessError) as error:
            raise JournalError from error
        if p.returncode != 0 and not (p.returncode == 1 and not p.stderr.strip() and not p.stdout.strip()):
            raise JournalError
        if any(s in p.stderr.lower() for s in (b"permission", b"access denied", b"no journal files")):
            raise JournalError
        return p.stdout.splitlines()

    # With insufficient permissions journalctl can return success and no data.
    if not any(row.startswith(b"{") for row in invoke(["-n", "1", "--output-fields=PRIORITY"])):
        raise JournalError
    # Read newest first. Include the boundary cursor in the next page, since
    # multiple kernel messages can have the same timestamp. Never persist it.
    options = ["--output-fields=MESSAGE,_TRANSPORT",
               "--grep=amdgpu", "--case-sensitive=no", "--reverse", "-n", str(LIMIT)]
    events = set()
    cursor = None
    for _ in range(12):
        start = "--cursor=" + cursor if cursor else "--since=@" + str(int(since))
        lines = invoke(options + [start])
        events.update(event for row in lines if (event := decode(row)) is not None
                      and event.us >= int(since) * 1_000_000)
        if len(lines) < LIMIT:
            return chronological(events)[-LIMIT:], len(events) > LIMIT
        try:
            oldest = json.loads(lines[-1])
            if int(oldest["__REALTIME_TIMESTAMP"]) < int(since) * 1_000_000:
                return chronological(events)[-LIMIT:], len(events) > LIMIT
            boundary = oldest["__CURSOR"]
        except (ValueError, KeyError, TypeError):
            break
        if not isinstance(boundary, str) or not boundary or boundary == cursor:
            break
        cursor = boundary
    return chronological(events)[-LIMIT:], True


def state_path():
    root = Path(os.environ.get("XDG_STATE_HOME") or Path.home() / ".local/state")
    if not root.is_absolute():
        root = Path.home() / ".local/state"
    return root / "sentinelle" / "history.json"


class History:
    def __init__(self, path=None):
        self.path = path or state_path()
        self.events = []
        self.language = ""
        self.checked = 0
        self.auto = True
        self.paused = False
        self.resume_at = 0
        self.background = True
        self.tray_only = True
        self.saved = True
        self.damaged = False

    def load(self):
        try:
            data = json.loads(self.path.read_text(encoding="utf-8"))
            if not isinstance(data, dict) or not isinstance(data.get("events"), list):
                raise ValueError("Invalid history")
            events = []
            for row in data["events"]:
                if not isinstance(row, list) or len(row) != 5:
                    raise ValueError("Invalid history")
                event = Event(*row)
                if not event.valid():
                    raise ValueError("Invalid history")
                events.append(event)
            language = data.get("language", "")
            checked = data.get("checked", 0)
            resume_at = data.get("resume_at", 0)
            if not isinstance(language, str) or type(checked) is not int or checked < 0 or type(resume_at) is not int or resume_at < 0:
                raise ValueError("Invalid history")
            for key in ("auto", "paused", "background", "tray_only"):
                if key in data and type(data[key]) is not bool:
                    raise ValueError("Invalid history")
            self.events = events
            self.language = language
            self.checked = checked
            self.auto = data.get("auto", True)
            self.paused = data.get("paused", False)
            self.resume_at = resume_at
            self.background = data.get("background", True)
            self.tray_only = data.get("tray_only", True)
        except FileNotFoundError:
            pass
        except (OSError, ValueError, TypeError, KeyError, OverflowError):
            self.events = []
            self.language = ""
            self.checked = 0
            self.auto = False
            self.paused = True
            self.resume_at = 0
            self.background = True
            self.tray_only = True
            self.saved = False
            self.damaged = True
        self.merge([], time.time())

    def merge(self, new, now):
        low, high = (now - 30 * DAY) * 1e6, (now + 300) * 1e6
        recent = () if self.paused else (e for e in new if e.us >= self.resume_at)
        self.events = chronological(e for e in set(self.events).union(recent) if low <= e.us <= high)[-LIMIT:]

    def pause(self, value, now):
        if self.paused and not value:
            if self.damaged:
                # Preserve the original before explicit recovery via Resume.
                try:
                    backup = self.path.with_name(self.path.name + "." + str(time.time_ns()) + ".bak")
                    self.path.rename(backup)
                except OSError:
                    return
                self.damaged = False
            self.resume_at = int(now * 1e6)
        self.paused = value

    def save(self):
        if self.damaged:
            return False
        payload = dict(language=self.language, auto=self.auto, checked=self.checked,
                       paused=self.paused, resume_at=self.resume_at,
                       background=self.background, tray_only=self.tray_only,
                       events=[[e.us, e.boot, e.device, e.kind, e.queue] for e in self.events])
        tmp = None
        try:
            self.path.parent.mkdir(parents=True, mode=0o700, exist_ok=True)
            with NamedTemporaryFile("w", dir=self.path.parent, delete=False, encoding="utf-8") as file:
                tmp = Path(file.name)
                json.dump(payload, file, separators=(",", ":"))
                file.flush()
                os.fsync(file.fileno())
            tmp.replace(self.path)
            self.saved = True
            return True
        except OSError:
            self.saved = False
            if tmp:
                try:
                    tmp.unlink(missing_ok=True)
                except OSError:
                    pass
            return False


def demo_events():
    start = int(datetime(2025, 5, 15, 16, 25, 3).timestamp() * 1e6)
    return [Event(start + offset * 1_000_000, "a" * 16, "", kind, queue)
            for offset, kind, queue in [(0, "timeout", "gfx"), (1, "reset", ""), (4, "restored", ""),
                                        (-1880, "memoryFault", ""), (-3940, "resetFailed", ""),
                                        (-7885, "timeout", "sdma"), (-12450, "firmware", "")]]
