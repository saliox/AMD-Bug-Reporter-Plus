"""Run in a private Xvfb display using only the program's synthetic demo."""
from pathlib import Path
import sys
import time

from amd_bug_reporter.desktop import Dashboard, Gdk, Gtk, setup
from amd_bug_reporter.i18n import CODES
from amd_bug_reporter import BRAND


def draw():
    for _ in range(12):
        while Gtk.events_pending():
            Gtk.main_iteration_do(False)
        time.sleep(0.01)


app = Gtk.Application(application_id="io.github.saliox.Sentinelle.Test")
app.register(None)
setup()
window = Dashboard(app, True, Path("demo.pyz"))
draw()
assert len(window.rows.get_children()) == 5
assert BRAND in window.get_title()
assert "GFX" in window.body.get_text()
window.copy.clicked()
assert Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD).wait_for_text() == window.body.get_text()
def choose(key):
    item = next(i for i in window.tray_menu.get_children() if i.get_name() == key)
    item.activate()
    draw()

choose("pauseMonitor")
assert window.store.paused and window.t("paused") in window.status.get_text()
choose("resumeMonitor")
assert not window.store.paused
assert window.on_close() and not window.closed
window.present()
choose("trayOnly")
assert not window.store.tray_only
window.filter.set_active_id("reset")
draw()
assert "GFX" in window.body.get_text()
window.filter.set_active_id("memoryFault")
draw()
assert len(window.rows.get_children()) == 1
for code in CODES:
    window.language.set_active_id(code)
    draw()
    assert window.t("memoryFault") in window.body.get_text()
    assert window.language.get_active_id() == code
    assert window.filter_id == "memoryFault"
    assert window.get_size().width <= 1280 and window.get_size().height <= 800
    assert window.copy.get_label() == window.t("copy")
choose("quit")
assert window.closed
window = Dashboard(app, True, Path("demo.pyz"))
window.language.set_active_id("en")
draw()
area = window.get_window()
shot = Gdk.pixbuf_get_from_window(area, 0, 0, area.get_width(), area.get_height())
assert shot and shot.savev("bin/linux/linux.png", "png", [], [])
window.indicator_online()
draw()
assert window.indicator is not None
assert window.on_close() is True and not window.get_visible()
choose("show")
assert window.get_visible()
choose("pauseMonitor")
assert window.store.paused
choose("resumeMonitor")
assert not window.store.paused
window.on_close()
window.indicator_offline()
draw()
assert window.get_visible()
choose("background")
assert window.on_close() is False and window.closed
window.destroy()
print("GTK controls, clipboard, filters, 13 translations and synthetic screenshot OK")
