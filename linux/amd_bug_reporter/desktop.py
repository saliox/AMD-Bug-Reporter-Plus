"""GTK 3 dashboard. All journal and network reads run off the GTK thread."""
from datetime import datetime
import os
from pathlib import Path
import threading
import tempfile
import time

import gi
gi.require_version("Gtk", "3.0")
gi.require_version("Gdk", "3.0")
from gi.repository import Gdk, GdkPixbuf, Gio, GLib, Gtk, Pango

from . import BRAND, REPO, TRACKER, VERSION, updates
from .i18n import CODES, asset, catalog, detect, translations
from .monitor import DAY, History, JournalError, demo_events, group, primary, read_journal, report

CSS = b"""
window.frame { background: #f2f5fa; color: #172436; }
.frame label { font-family: Cantarell, 'Noto Sans', sans-serif; font-size: 10.5pt; color: #182539; }
.frame .hero { background: #152233; padding: 18px 24px; }
.frame .title { color: white; font-size: 18pt; font-weight: 800; }
.frame .sub { color: #c4d5e7; font-size: 10pt; }
.frame .live { color: #83e6ca; font-weight: bold; }
.frame .warn { color: #ffd297; font-weight: bold; }
.frame .card { background: #fff; border: 1px solid #d6deea; border-radius: 12px; }
.frame .heading { font-size: 12pt; font-weight: bold; }
.frame .headline { font-size: 16pt; font-weight: bold; }
.frame .strong { font-weight: bold; }
.frame .muted { font-size: 10pt; color: #55687e; }
.frame .tag { color: #b51c40; background: #ffedf1; border-radius: 12px; padding: 4px 10px; font-weight: bold; }
.frame .report { background: #f2f5fa; border-radius: 9px; padding: 14px; color: #2e435e; }
.frame list { background: transparent; padding: 1px; }
.frame row { padding: 12px 14px; border-bottom: 1px solid #e7edf5; border-left: 3px solid transparent; }
.frame row:selected { background: #fff2f5; border-left-color: #da2149; }
.frame row:hover { background: #eef4fa; }
.frame .dot { color: #bf1b42; background: #ffe8ee; border-radius: 16px; }
.frame button { background: #fff; border: 1px solid #cbd6e5; border-radius: 7px; color: #1b2c40; box-shadow: none; padding: 6px 13px; }
.frame button label { font-weight: 600; font-size: 10pt; text-shadow: none; }
.frame button:hover { background: #eff5fc; border-color: #93abc4; }
.frame .primary { background: #18273b; border-color: #18273b; }
.frame .primary:hover { background: #294762; }
.frame .primary label { color: white; }
.frame button:disabled { opacity: 0.53; }
.frame .divider { background: #dde4ee; min-height: 1px; }
"""


def style(widget, name):
    widget.get_style_context().add_class(name)
    return widget


def box(vertical=False, spacing=0, margin=0):
    return Gtk.Box(orientation=Gtk.Orientation.VERTICAL if vertical else Gtk.Orientation.HORIZONTAL,
                   spacing=spacing, margin=margin)


def label(text="", name="", wrap=False, align=0):
    item = Gtk.Label(label=text, xalign=align)
    if name:
        style(item, name)
    if wrap:
        item.set_line_wrap(True)
        item.set_line_wrap_mode(Pango.WrapMode.WORD_CHAR)
        item.set_max_width_chars(38)
    return item


def put(parent, child, fill=False):
    parent.pack_start(child, fill, fill, 0)
    return child


def button(text, call, accent=False):
    widget = Gtk.Button(label=text)
    if accent:
        style(widget, "primary")
    widget.connect("clicked", lambda *_: call())
    return widget


def later(action, receive):
    def job():
        try:
            result = action()
        except Exception as error:
            result = error
        GLib.idle_add(receive, result)
    threading.Thread(target=job, daemon=True).start()


def setup():
    css = Gtk.CssProvider()
    css.load_from_data(CSS)
    Gtk.StyleContext.add_provider_for_screen(Gdk.Screen.get_default(), css, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)


class Dashboard(Gtk.ApplicationWindow):
    filters = ("all", "timeout", "memoryFault", "reset", "failure")

    def __init__(self, app, demo, path):
        super().__init__(application=app, title=BRAND)
        self.demo, self.path = demo, path
        self.set_default_size(964, 636)
        style(self, "frame")
        loader = GdkPixbuf.PixbufLoader.new_with_type("png")
        loader.write(asset("docs/icone.png"))
        loader.close()
        self.set_icon(loader.get_pixbuf())
        self.store = History()
        if demo:
            self.store.events = demo_events()
        else:
            self.store.load()
        self.portable = not demo and updates.eligible(path)
        self.filter_id = "all"
        self.last = None
        self.warning = "" if self.store.saved else "diskError"
        self.selected = None
        self.busy = self.updating = self.closed = False
        self.ready = None
        self.generation = 0
        self.update_status = ""
        self.update_ui = None
        self.retry_after = 0
        self.scan_generation = 0
        self.indicator = self.tray = self.tray_menu = None
        self.icons = None
        self.quitting = False
        self.connect("delete-event", self.on_close)
        self.connect("destroy", self.shutdown)
        self.build()
        if not demo:
            self.create_tray()
            self.refresh()
            GLib.timeout_add_seconds(20, self.refresh)

    def build(self):
        if self.get_child():
            self.get_child().destroy()
        self.t = t = translations(self.store.language)
        self.set_title(BRAND + "  ·  " + t("independent"))
        root = box(True)
        self.add(root)
        top = put(root, style(box(False, 16), "hero"))
        icon = self.get_icon().scale_simple(54, 54, GdkPixbuf.InterpType.BILINEAR)
        put(top, Gtk.Image.new_from_pixbuf(icon))
        title = put(top, box(True, 4), True)
        put(title, label(BRAND, "title"))
        put(title, label("Linux    ·    AMDGPU    ·    " + t("independent"), "sub"))
        state = put(top, box(True, 4))
        state.set_valign(Gtk.Align.CENTER)
        self.status = put(state, label(align=1))
        self.time = put(state, label(name="sub", align=1))
        self.quick = put(top, Gtk.MenuButton())
        self.quick.add(Gtk.Image.new_from_icon_name("open-menu-symbolic", Gtk.IconSize.BUTTON))
        self.quick.set_valign(Gtk.Align.CENTER)
        self.quick.set_tooltip_text(t("menu"))
        self.quick.get_accessible().set_name(t("menu"))
        self.update_menus()
        center = put(root, box(False, 16, 20), True)
        left = put(center, style(box(True), "card"))
        left.set_size_request(345, 394)
        head = put(left, box(False, 8, 14))
        put(head, label(t("history"), "heading"))
        self.count = put(head, label(name="muted"), True)
        self.filter = put(head, Gtk.ComboBoxText())
        self.filter.get_accessible().set_name(t("filter"))
        for key in self.filters:
            self.filter.append(key, t(key))
        self.filter.set_active_id(self.filter_id)
        self.filter.connect("changed", self.set_filter)
        put(left, style(Gtk.Separator(), "divider"))
        scroll = put(left, Gtk.ScrolledWindow(), True)
        scroll.set_policy(Gtk.PolicyType.NEVER, Gtk.PolicyType.AUTOMATIC)
        self.rows = Gtk.ListBox()
        self.rows.set_selection_mode(Gtk.SelectionMode.SINGLE)
        self.rows.connect("row-selected", self.choose)
        scroll.add(self.rows)
        right = put(center, style(box(True), "card"), True)
        title = put(right, box(False, 8, 19))
        put(title, label(t("details"), "heading"), True)
        put(title, label(t("localOnly"), "tag"))
        put(right, style(Gtk.Separator(), "divider"))
        detail = put(right, box(True, 14, 20), True)
        self.heading = put(detail, label(name="headline", wrap=True))
        self.body = put(detail, label(name="report", wrap=True), True)
        self.body.set_selectable(True)
        self.body.set_yalign(0)
        put(detail, label(t("off"), "muted", True))
        actions = put(detail, box(False, 10))
        self.copy = put(actions, button(t("copy"), self.copy_report, True), True)
        put(actions, button(t("tracker"), self.tracker), True)
        actions.set_homogeneous(True)
        footer = put(root, box(False, 10))
        footer.set_margin_bottom(18)
        footer.set_margin_start(22)
        footer.set_margin_end(22)
        put(footer, label(t("language"), "strong"))
        self.language = put(footer, Gtk.ComboBoxText())
        self.language.get_accessible().set_name(t("language"))
        self.language.append("auto", "Linux  ·  " + catalog(detect())["lang"])
        for code in CODES:
            self.language.append(code, catalog(code)["lang"])
        self.language.set_active_id(self.store.language if self.store.language in CODES else "auto")
        self.language.connect("changed", self.set_language)
        put(footer, box(), True)
        put(footer, button(t("bug"), self.bug))
        put(footer, button(t("news"), self.news))
        put(footer, button(t("quit"), self.quit_app))
        self.display()
        self.show_all()

    def create_tray(self):
        # A modern desktop may offer StatusNotifier, XEmbed or neither.
        try:
            bus = Gio.bus_get_sync(Gio.BusType.SESSION, None)
            self.watcher = Gio.bus_watch_name_on_connection(
                bus, "org.kde.StatusNotifierWatcher", Gio.BusNameWatcherFlags.NONE,
                self.indicator_online, self.indicator_offline)
        except GLib.Error:
            self.classic_tray()

    def classic_tray(self):
        if self.closed or self.tray:
            return
        self.tray = Gtk.StatusIcon.new_from_pixbuf(self.get_icon())
        self.tray.set_tooltip_text(BRAND)
        self.tray.connect("activate", lambda *_: self.popup(1, Gtk.get_current_event_time()))
        self.tray.connect("popup-menu", lambda icon, btn, stamp: self.popup(btn, stamp))
        self.tray.connect("notify::embedded", lambda *_: self.recover_window())
        self.tray.set_visible(True)

    def indicator_online(self, *_):
        if self.closed:
            return
        try:
            gi.require_version("AyatanaAppIndicator3", "0.1")
            from gi.repository import AyatanaAppIndicator3 as Indicator
            self.icons = tempfile.TemporaryDirectory()
            Path(self.icons.name, "amd-bug-reporter-plus.png").write_bytes(asset("docs/icone.png"))
            app = Indicator.Indicator.new_with_path("amd-bug-reporter-plus", "amd-bug-reporter-plus",
                                                    Indicator.IndicatorCategory.APPLICATION_STATUS, self.icons.name)
            app.set_menu(self.tray_menu)
            app.set_status(Indicator.IndicatorStatus.ACTIVE)
            self.indicator = app
            if self.tray:
                self.tray.set_visible(False)
                self.tray = None
        except (ValueError, ImportError, AttributeError, OSError, GLib.Error):
            self.classic_tray()

    def indicator_offline(self, *_):
        self.indicator = None
        self.classic_tray()
        self.recover_window()

    def can_hide(self):
        return bool(self.indicator or (self.tray and self.tray.is_embedded()))

    def recover_window(self):
        if not self.closed and not self.get_visible() and not self.can_hide():
            self.show()
            self.iconify()

    def popup(self, button_no, stamp):
        self.tray_menu.popup(None, None, Gtk.StatusIcon.position_menu, self.tray, button_no, stamp)

    def quick_menu(self):
        menu = Gtk.Menu()
        def action(key, callback, checked=None):
            cls = Gtk.MenuItem if checked is None else Gtk.CheckMenuItem
            item = cls.new_with_label(self.t(key))
            if checked is not None:
                item.set_active(checked)
            item.set_name(key)
            item.connect("activate", lambda *_: callback())
            menu.append(item)
            return item
        action("show", self.present)
        action("resumeMonitor" if self.store.paused else "pauseMonitor", self.pause)
        menu.append(Gtk.SeparatorMenuItem())
        action("background", lambda: self.toggle("background"), self.store.background)
        action("trayOnly", lambda: self.toggle("tray_only"), self.store.tray_only).set_sensitive(self.store.background)
        menu.append(Gtk.SeparatorMenuItem())
        action("bug", self.bug)
        action("news", self.news)
        action("quit", self.quit_app)
        menu.show_all()
        return menu

    def update_menus(self):
        self.quick.set_popup(self.quick_menu())
        self.tray_menu = self.quick_menu()
        if self.indicator:
            self.indicator.set_menu(self.tray_menu)

    def toggle(self, field):
        setattr(self.store, field, not getattr(self.store, field))
        self.save()
        self.update_menus()
        self.update_status_bar()

    def pause(self):
        self.scan_generation += 1
        self.store.pause(not self.store.paused, time.time())
        self.save()
        self.update_menus()
        self.display()
        if not self.store.paused and not self.demo:
            self.refresh()

    def shutdown(self, *_):
        self.closed = True
        if hasattr(self, "watcher"):
            Gio.bus_unwatch_name(self.watcher)
        if self.tray:
            self.tray.set_visible(False)
        self.indicator = None
        if self.icons:
            self.icons.cleanup()

    def save(self):
        if not self.demo:
            if not self.store.save():
                self.warning = "diskError"
            elif self.warning == "diskError":
                self.warning = ""

    def set_language(self, widget):
        code = widget.get_active_id()
        if code:
            self.store.language = "" if code == "auto" else code
            self.save()
            self.build()

    def set_filter(self, widget):
        if widget.get_active_id():
            self.filter_id = widget.get_active_id()
            self.display()

    def update_status_bar(self):
        t = self.t
        key = "recovery" if self.store.damaged else self.warning or ("demo" if self.demo else "monitor" if self.last else "starting")
        if self.store.paused and self.warning != "diskError":
            self.status.set_text("●  " + t("paused"))
            self.time.set_text(t("resumeMonitor") + "   ·   ☰")
            return
        self.status.set_text("●  " + t("review" if self.warning else key))
        self.status.get_style_context().remove_class("warn" if not self.warning else "live")
        style(self.status, "warn" if self.warning else "live")
        self.time.set_line_wrap(True)
        self.time.set_max_width_chars(46)
        when = "16:30:00" if self.demo else datetime.fromtimestamp(self.last).strftime("%H:%M:%S") if self.last else ""
        self.time.set_text(t(key) if self.warning else t("last", when) if when else "")

    def display(self):
        self.update_status_bar()
        t = self.t
        for row in self.rows.get_children():
            row.destroy()
        current = None
        def category(name):
            if name in ("timeout", "memoryFault"):
                return name
            return "reset" if name in ("reset", "resetFailed", "restored") else "failure"

        for incident in group(self.store.events):
            kind = primary(incident)
            if self.filter_id != "all" and not any(category(e.kind) == self.filter_id for e in incident):
                continue
            row = Gtk.ListBoxRow()
            row.incident = incident
            content = box(False, 10)
            row.add(content)
            symbol = put(content, label("!" if category(kind) != "reset" else "↻", "dot", align=.5))
            symbol.set_size_request(32, 32)
            symbol.set_valign(Gtk.Align.CENTER)
            summary = put(content, box(True, 4), True)
            name = put(summary, label(t(kind), "strong"))
            name.set_max_width_chars(30)
            name.set_ellipsize(Pango.EllipsizeMode.END)
            name.set_tooltip_text(t(kind))
            date = datetime.fromtimestamp(incident[0].us / 1e6)
            put(summary, label(date.strftime("%d %b   ·   %H:%M"), "muted"))
            self.rows.add(row)
            if incident[0] == self.selected:
                current = row
        self.count.set_text(str(len(self.rows.get_children())))
        self.rows.show_all()
        current = current or self.rows.get_row_at_index(0)
        if current:
            self.rows.select_row(current)
        else:
            self.choose(self.rows, None)

    def choose(self, widget, row):
        t = self.t
        self.copy.set_sensitive(row is not None)
        self.copy.set_label(t("copy"))
        if row is None:
            self.heading.set_text(t("noResults" if self.store.events else "empty"))
            self.body.set_text(t("pauseHelp" if self.store.paused else self.warning or ("changeFilter" if self.store.events else "next")))
            return
        self.selected = row.incident[0]
        kind = primary(row.incident)
        self.heading.set_text(t("gpuTitle" if kind == "timeout" else kind))
        self.body.set_text(report(row.incident, t))

    def copy_report(self):
        clipboard = Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD)
        clipboard.set_text(self.body.get_text(), -1)
        clipboard.store()
        self.copy.set_label(self.t("copied"))

    def refresh(self):
        if self.closed:
            return False
        if self.busy:
            return True
        now = int(time.time())
        if (self.portable and self.store.auto and self.store.saved and now >= self.retry_after
                and not 0 <= now - self.store.checked < DAY):
            self.check()
        if not self.store.saved and not self.store.damaged:
            self.save()
            self.update_status_bar()
        if self.store.paused:
            return True
        generation = self.scan_generation
        start = self.last - 60 if self.last and self.last <= now else now - 7 * DAY
        start = max(start, self.store.resume_at // 1_000_000)
        self.busy = True

        def done(result):
            self.busy = False
            if self.closed or generation != self.scan_generation:
                return
            old = self.store.events
            before = self.warning
            if isinstance(result, Exception):
                self.warning = "journalError"
            else:
                found, partial = result
                if not partial:
                    self.last = now
                self.warning = "partialLinux" if partial else ""
                self.store.merge(found, now)
                if old != self.store.events:
                    self.save()
            if not self.store.saved:
                self.warning = "diskError"
            if old != self.store.events or self.warning != before:
                self.display()
            else:
                self.update_status_bar()
        later(lambda: read_journal(start), done)
        return True

    def open(self, url):
        try:
            Gtk.show_uri_on_window(self, url, Gdk.CURRENT_TIME)
        except GLib.Error:
            self.prompt(self.t("openFail"), url, self.t("close"))

    def prompt(self, title, body, accept):
        dialog = Gtk.MessageDialog(transient_for=self, modal=True, text=title)
        dialog.format_secondary_text(body)
        dialog.add_button(self.t("cancel"), Gtk.ResponseType.CANCEL)
        dialog.add_button(accept, Gtk.ResponseType.OK)
        dialog.set_default_response(Gtk.ResponseType.CANCEL)
        response = dialog.run()
        dialog.destroy()
        return response == Gtk.ResponseType.OK

    def tracker(self):
        if self.prompt("AMDGPU   ·   GitLab", self.t("trackerInfo"), self.t("tracker")):
            self.open(TRACKER)

    def bug(self):
        t = self.t
        if self.prompt(t("issueLead"), t("public") + "\n\n" + t("private"), t("openIssue")):
            self.open(REPO + "/issues/new?template=bug.yml&version=" + VERSION)

    def check(self):
        if self.updating or self.ready or not self.portable:
            return
        self.generation += 1
        current = self.generation
        self.updating = True
        self.update_status = "updateWorking"
        if self.update_ui:
            self.update_ui()

        def done(result):
            if self.closed or current != self.generation:
                return
            self.updating = False
            if isinstance(result, Exception):
                self.update_status = "updateFail"
                self.retry_after = time.time() + 900
            else:
                self.store.checked = int(time.time())
                self.save()
                self.ready = result
                self.update_status = "updateReady" if result else "updateOk"
            if self.update_ui:
                self.update_ui()
        later(updates.candidate, done)

    def news(self):
        t = self.t
        dialog = Gtk.Dialog(title=t("news"), transient_for=self, modal=True)
        dialog.add_button(t("close"), Gtk.ResponseType.CLOSE)
        area = put(dialog.get_content_area(), box(True, 14, 20))
        put(area, label(BRAND + "    ·    " + VERSION))
        put(area, label(t("linuxNews"), wrap=True))
        if self.portable:
            auto = put(area, Gtk.CheckButton.new_with_label(t("updateAuto")))
            auto.set_active(self.store.auto)
            status = put(area, label(wrap=True))
            action = put(area, button(t("updateCheck"), lambda: dialog.response(10) if self.ready else self.check()))

            def show_update():
                key = self.update_status or ("updateHint" if self.store.auto else "updateOff")
                if self.ready and not self.store.auto:
                    key = "updateManual"
                status.set_text(t(key, self.ready[0] if self.ready else ""))
                action.set_sensitive(not self.updating)
                action.set_label(t("updateRestart" if self.ready else "updateCheck"))

            def change(widget):
                self.store.auto = widget.get_active()
                self.generation += 1
                self.ready, self.updating, self.update_status = None, False, ""
                self.save()
                show_update()
            auto.connect("toggled", change)
            self.update_ui = show_update
            show_update()
        put(area, button(t("log"), lambda: self.open(REPO + "/blob/main/CHANGELOG.md")))
        put(area, button(t("latest"), lambda: self.open(REPO + "/releases/latest")))
        dialog.show_all()
        result = dialog.run()
        self.update_ui = None
        dialog.destroy()
        if result == 10 and self.apply():
            os.execv("/usr/bin/python3", ["/usr/bin/python3", str(self.path)])

    def apply(self):
        if not self.ready:
            return False
        try:
            updates.install(self.path, self.ready)
            return True
        except Exception:
            self.prompt(BRAND, self.t("updateFail"), self.t("close"))
            return False

    def quit_app(self):
        self.quitting = True
        if self.on_close() is False:
            self.destroy()

    def on_close(self, *_):
        if not self.quitting and self.store.background:
            if self.store.tray_only and self.can_hide():
                self.hide()
            else:
                self.iconify()
            return True
        if self.ready and self.store.auto:
            self.apply()
        self.closed = True
        return False


def run(demo, path):
    app = Gtk.Application(application_id="io.github.saliox.Sentinelle" + (".Demo" if demo else ""))

    def activate(application):
        window = application.get_active_window() or next(iter(application.get_windows()), None)
        if window is None:
            setup()
            window = Dashboard(application, demo, path)
        window.present()
    app.connect("activate", activate)
    return app.run([])
