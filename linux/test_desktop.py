"""Run in a private Xvfb display using only the program's synthetic demo."""
from pathlib import Path
import sys
import time

from sentinelle.desktop import Dashboard, Gdk, Gtk, setup
from sentinelle.i18n import CODES
from sentinelle import BRAND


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
window.destroy()
window = Dashboard(app, True, Path("demo.pyz"))
window.language.set_active_id("en")
draw()
area = window.get_window()
shot = Gdk.pixbuf_get_from_window(area, 0, 0, area.get_width(), area.get_height())
assert shot and shot.savev("bin/linux/linux.png", "png", [], [])
window.destroy()
print("GTK controls, clipboard, filters, 13 translations and synthetic screenshot OK")
