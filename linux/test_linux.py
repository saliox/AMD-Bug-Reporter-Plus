"""Synthetic tests only. No host journal, hardware or network access."""
from io import BytesIO
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch
import zipfile

from amd_bug_reporter import BRAND
from amd_bug_reporter.i18n import CODES, catalog, detect, translations
from amd_bug_reporter.monitor import (Event, History, JournalError, classify, decode, demo_events,
                                group, primary, read_journal, report)
from amd_bug_reporter import updates

NOW = 1770000000


def sample(message, offset=0, boot="example", source="kernel"):
    return json.dumps({"_TRANSPORT": source, "_BOOT_ID": boot,
                       "__REALTIME_TIMESTAMP": str((NOW + offset) * 1000000), "MESSAGE": message}).encode()


class MonitorTest(unittest.TestCase):
    def test_driver_formats(self):
        for message, key in [
            ("amdgpu 0000:03:00.0: amdgpu: ring gfx_0.0.0 timeout, signaled seq=12", "timeout"),
            ("[drm:amdgpu_job_timedout [amdgpu]] *ERROR* ring sdma0 timeout", "timeout"),
            ("amdgpu: GPU reset begin!", "reset"),
            ("amdgpu: GPU reset succeeded, trying to resume", "reset"),
            ("amdgpu: GPU reset failed, -1", "resetFailed"),
            ("amdgpu: [gfxhub0] no-retry page fault (src_id:0 ring:4)", "memoryFault"),
            ("amdgpu: VM_L2_PROTECTION_FAULT_STATUS:0x0", "memoryFault"),
            ("amdgpu: Direct firmware load for amdgpu/example.bin failed", "firmware"),
            ("amdgpu 0000:03:00.0: probe with driver amdgpu failed", "initFailed"),
            ("amdgpu: SMU timed out", "driverTimeout"),
            ("[drm:dc_test [amdgpu]] *ERROR* link unavailable", "failure")
        ]:
            with self.subTest(message=message):
                self.assertEqual(decode(sample(message)).kind, key)

    def test_reset_outcome(self):
        for text, kind in [("GPU reset(1) succeeded!", "restored"), ("GPU reset(2) failed", "resetFailed"),
                           ("GPU reset end with ret = -5", "resetFailed"), ("GPU reset end with ret = 0", "restored")]:
            self.assertEqual(classify("amdgpu: " + text)[0], kind)
        rows = [decode(sample("amdgpu: " + msg)) for msg in
                ("GPU reset succeeded!", "ring gfx timeout", "GPU reset begin!")]
        self.assertEqual([x.kind for x in group(rows)[0]], ["timeout", "reset", "restored"])
        rows.append(decode(sample("amdgpu: GPU reset(1) failed", 1)))
        self.assertEqual(primary(group(rows)[0]), "resetFailed")

    def test_ambiguous_gpu_and_repeated_timeouts(self):
        a = decode(sample("amdgpu 0000:03:00.0: ring gfx timeout"))
        b = decode(sample("amdgpu 0000:04:00.0: ring gfx timeout", 2))
        middle = decode(sample("amdgpu: GPU reset begin", 1))
        self.assertIn([middle], group([a, middle, b]))
        self.assertEqual(len(group([a, middle])), 1)
        repeated = [decode(sample("amdgpu: ring gfx timeout", i)) for i in range(3)]
        self.assertEqual(report(group(repeated)[0], str).count("timeout"), 3)

    def test_storage_recovers(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "state.json"
            h = History(path)
            with patch("amd_bug_reporter.monitor.NamedTemporaryFile", side_effect=OSError):
                self.assertFalse(h.save())
            self.assertTrue(h.save())
            self.assertTrue(h.saved)
            path.write_text("{")
            h.load()
            self.assertTrue(h.paused)
            self.assertFalse(h.save())
            h.pause(False, NOW)
            self.assertTrue(h.save())
            self.assertEqual(next(Path(d).glob("*.bak")).read_text(), "{")
            path.write_text(json.dumps({"events": [[NOW * 1000000, "a"*16, [], "timeout", ""], None]}))
            restored = History(path)
            restored.load()
            self.assertEqual(restored.events, [])

    def test_invalid_history_is_preserved(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "history.json"
            original = json.dumps({"events": [None], "auto": False})
            path.write_text(original)
            h = History(path)
            h.load()
            self.assertTrue(h.damaged)
            self.assertTrue(h.paused)
            self.assertFalse(h.saved)
            self.assertFalse(h.save())
            self.assertEqual(path.read_text(), original)
            h.pause(False, NOW)
            self.assertTrue(h.save())
            self.assertEqual(next(Path(d).glob("*.bak")).read_text(), original)

    def test_invalid_history_preferences(self):
        for field, value in [("auto", 0), ("background", 0), ("tray_only", 0),
                             ("checked", -1), ("resume_at", -1), ("language", None), ("paused", 0)]:
            with self.subTest(field=field), tempfile.TemporaryDirectory() as d:
                path = Path(d) / "history.json"
                path.write_text(json.dumps({"events": [], field: value}))
                h = History(path)
                h.load()
                self.assertTrue(h.damaged)
                self.assertTrue(h.paused)
                self.assertFalse(h.saved)

    def test_paged_journal(self):
        def read(args, **opts):
            if "--output-fields=PRIORITY" in args:
                return subprocess.CompletedProcess(args, 0, b"{}", b"")
            self.assertIn("--reverse", args)
            page = next((i for i in args if i.startswith("--cursor=")), None)
            start = int(page.split("=")[1]) if page else 0
            rows = []
            for i in range(start, min(start + 5000, 5001)):
                row = json.loads(sample("amdgpu: GPU reset begin!" if i == 5000 else "amdgpu: init", -i))
                row["__CURSOR"] = str(i)
                rows.append(json.dumps(row).encode())
            return subprocess.CompletedProcess(args, 0, b"\n".join(rows), b"")
        rows, partial = read_journal(NOW - 6000, read)
        self.assertFalse(partial)
        self.assertEqual([e.kind for e in rows], ["reset"])

    def test_irrelevant_messages(self):
        for line in ["i915: GPU reset begin", "NVRM: GPU hang", "amdgpu: ring gfx uses VM inv eng 2",
                     "amdgpu: GPU reset method=1", "amdgpu: firmware loaded", "AMD-Vi: device timeout",
                     "app: amdgpu: GPU reset failed", "amdgpu: ring gfx test succeeded"]:
            self.assertIsNone(classify(line))
        self.assertIsNone(decode(sample("amdgpu: GPU reset begin", source="stdout")))
        for line in [b"{}", b"null", b"[]", b"invalid", b'{"MESSAGE":null}']:
            self.assertIsNone(decode(line))

    def test_grouping(self):
        first = decode(sample("amdgpu 0000:03:00.0: ring gfx timeout"))
        reset = decode(sample("amdgpu 0000:03:00.0: GPU reset begin", 4))
        recovered = decode(sample("amdgpu 0000:03:00.0: GPU reset succeeded", 6))
        self.assertEqual(group([first, reset, first, recovered]), [[first, reset, recovered]])
        for extra in [decode(sample("amdgpu 0000:04:00.0: GPU reset begin", 1)),
                      decode(sample("amdgpu: GPU reset begin", 1, "another boot")),
                      decode(sample("amdgpu: GPU reset begin", 31))]:
            self.assertEqual(len(group([first, extra])), 2)
        self.assertEqual(len(group([first, recovered, decode(sample("amdgpu: ring gfx timeout", 7))])), 2)
        self.assertEqual(len(group(demo_events())), 5)

    def test_history_and_privacy(self):
        private = "amdgpu 0000:07:00.1: [gfxhub] page fault for process EXAMPLE_NAME pid 9999 at /sample/example"
        event = decode(sample(private))
        with tempfile.TemporaryDirectory() as d:
            h = History(Path(d) / "events.json")
            h.merge([event, event, decode(sample(private, -32 * 86400))], NOW)
            h.language = "ja"
            h.auto = False
            self.assertTrue(h.save())
            text = h.path.read_text() + report([event], translations("en"))
            for token in ("EXAMPLE_NAME", "0000:07:00.1", "/sample", "9999", "example"):
                self.assertNotIn(token, text)
            restored = History(h.path)
            with patch("amd_bug_reporter.monitor.time.time", return_value=NOW):
                restored.load()
            self.assertEqual(restored.events, [event])
            self.assertEqual(restored.language, "ja")
            self.assertFalse(restored.auto)
            h.path.write_text("invalid")
            restored.load()
            self.assertFalse(restored.save())
            self.assertEqual(h.path.read_text(), "invalid")

    def test_journal(self):
        def read(args, **opts):
            self.assertIn("_TRANSPORT=kernel", args)
            self.assertNotIn("--boot", args)
            self.assertNotIn("shell", opts)
            if "--output-fields=PRIORITY" in args:
                return subprocess.CompletedProcess(args, 0, b"{}", b"")
            self.assertIn("--since=@10", args)
            return subprocess.CompletedProcess(args, 0, sample("amdgpu: GPU reset begin"), b"")
        self.assertEqual(len(read_journal(10, read)[0]), 1)
        for status, error in [(0, b""), (1, b"permission denied"), (2, b"no journal files")]:
            def denied(*args, **kwargs):
                return subprocess.CompletedProcess(args, status, b"", error)
            with self.assertRaises(JournalError):
                read_journal(10, denied)

    def test_pause(self):
        state = History()
        state.pause(True, NOW)
        event = decode(sample("amdgpu: GPU reset begin", 1))
        state.merge([event], NOW + 2)
        self.assertEqual(state.events, [])
        state.pause(False, NOW + 4)
        next_event = decode(sample("amdgpu: GPU reset begin", 6))
        state.merge([event, next_event], NOW + 8)
        self.assertEqual(state.events, [next_event])

    def test_i18n(self):
        for value, code in {"fr_CA.UTF-8": "fr", "zh_TW": "zh-Hant", "zh_HK": "zh-Hant",
                            "zh_CN": "zh-Hans", "pt_PT": "pt", "eo": "en", "ja_JP": "ja"}.items():
            self.assertEqual(detect({"LANG": value}), code)
        self.assertEqual(detect({"LANGUAGE": "pl:en", "LANG": "de"}), "pl")
        for code in CODES:
            t = translations(code)
            self.assertEqual(catalog(code).keys(), catalog("en").keys())
            self.assertIn(BRAND, t("issueLead"))
            for incident in group(demo_events()):
                self.assertIn(t(primary(incident)), report(incident, t))

    def test_real_journal_fixture(self):
        remote = next((p for p in (Path("/usr/lib/systemd/systemd-journal-remote"),
                                    Path("/lib/systemd/systemd-journal-remote")) if p.exists()), None)
        if remote is None:
            self.skipTest("systemd-journal-remote is available in Linux CI")
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "test.journal"
            body = ""
            for i, message in enumerate(("amdgpu: ring gfx timeout", "amdgpu: GPU reset begin!",
                                         "amdgpu: GPU reset succeeded", "i915: GPU reset failed")):
                body += (f"__REALTIME_TIMESTAMP={(NOW+i)*1000000}\n__MONOTONIC_TIMESTAMP={(i+1)*1000000}\n"
                         "_BOOT_ID=11111111111111111111111111111111\n_MACHINE_ID=22222222222222222222222222222222\n"
                         f"_TRANSPORT=kernel\nPRIORITY=3\nMESSAGE={message}\n\n")
            subprocess.run([str(remote), "--output=" + str(path), "-"], input=body.encode(), check=True)
            def fixture(args, **options):
                return subprocess.run([args[0], "--file=" + str(path)] + args[2:], **options)
            rows, partial = read_journal(NOW - 1, fixture)
            self.assertFalse(partial)
            self.assertEqual(len(rows), 3)
            self.assertEqual(len(group(rows)), 1)
            self.assertEqual(read_journal(NOW + 100, fixture), ([], False))
            with patch("amd_bug_reporter.monitor.LIMIT", 2):
                recent, partial = read_journal(NOW - 1, fixture)
                self.assertTrue(partial)
                self.assertEqual(recent, rows[-2:])
                page, partial = read_journal(NOW + 1, fixture)
                self.assertFalse(partial)
                self.assertEqual(page, rows[-2:])


class UpdatesTest(unittest.TestCase):
    def test_hosts(self):
        for url in ["https://github.com.invalid/", "http://github.com/", "file:///example"]:
            with self.assertRaises(ValueError):
                updates.check_url(url)
        updates.check_url(updates.API)

    def test_release(self):
        body = BytesIO()
        with zipfile.ZipFile(body, "w") as archive:
            archive.writestr("VERSION", b"1.10.0")
        release = dict(draft=False, prerelease=False, tag_name="v1.10.0")
        def fetch(url, limit):
            if url == updates.API:
                return json.dumps(release).encode()
            self.assertIn("AMD-Bug-Reporter-Plus-Linux.pyz", url)
            return b"fixture" if url.endswith(".sig") else body.getvalue()
        with self.assertRaises(ValueError):
            updates.candidate(fetch)
        def read():
            return updates.candidate(fetch, "1.5.0", lambda *_: None)
        self.assertEqual(read()[0], "1.10.0")
        release["tag_name"] = "v1.6.1"
        with self.assertRaises(ValueError):
            read()
        release["tag_name"] = "v1.2.0"
        self.assertIsNone(read())
        release["tag_name"] = "v2.0.0"
        release["prerelease"] = True
        self.assertIsNone(read())
        release["prerelease"] = False
        release["draft"] = True
        self.assertIsNone(read())

    def test_replacement(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "example.pyz"
            path.write_bytes(b"old")
            with patch.object(updates, "eligible", return_value=True), patch.object(updates, "verify"), \
                    patch.object(updates.subprocess, "run") as test:
                test.return_value.stdout = b"wrong"
                with self.assertRaises(ValueError):
                    updates.install(path, ("2.0.0", b"new", b"fixture"))
                self.assertEqual(path.read_bytes(), b"old")
                test.side_effect = [subprocess.CompletedProcess([], 0, b"2.0.0"),
                                    subprocess.TimeoutExpired("startup", 15)]
                with self.assertRaises(subprocess.TimeoutExpired):
                    updates.install(path, ("2.0.0", b"new", b"fixture"))
                self.assertEqual(path.read_bytes(), b"old")
                test.side_effect = None
                test.return_value.stdout = b"2.0.0"
                updates.install(path, ("2.0.0", b"new", b"fixture"))
                self.assertEqual(path.read_bytes(), b"new")

    def test_rollback_failure_preserves_previous_file(self):
        with tempfile.TemporaryDirectory() as d:
            path = Path(d) / "example.pyz"
            path.write_bytes(b"old")
            real_replace = updates.os.replace
            calls = 0
            def replace(source, destination):
                nonlocal calls
                calls += 1
                if calls == 2:
                    raise OSError("rollback failed")
                return real_replace(source, destination)
            with patch.object(updates, "eligible", return_value=True), patch.object(updates, "verify"), \
                    patch.object(updates.subprocess, "run") as test, patch("os.replace", side_effect=replace):
                test.side_effect = [subprocess.CompletedProcess([], 0, b"2.0.0"),
                                    subprocess.CalledProcessError(1, "startup")]
                with self.assertRaises(RuntimeError):
                    updates.install(path, ("2.0.0", b"new", b"fixture"))
            self.assertEqual(path.read_bytes(), b"new")
            backups = list(Path(d).glob("*.backup"))
            self.assertEqual(len(backups), 1)
            self.assertEqual(backups[0].read_bytes(), b"old")


if __name__ == "__main__":
    unittest.main(verbosity=2)
