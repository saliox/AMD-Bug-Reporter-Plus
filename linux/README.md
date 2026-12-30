# AMD Bug Reporter+ for Linux

When a game freezes, the AMDGPU driver may log a timeout, a reset and a recovery within seconds. The app groups those messages so you can copy a timeline without sharing your full system journal.

![A sample GPU timeout and recovery in the Linux app](../docs/linux.png)

## Install on Ubuntu or Debian

[Download the Debian package](https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/latest/download/AMD-Bug-Reporter-Plus-Linux.deb) and open it with your software installer. Or run this command in the download folder.

```sh
sudo apt install ./AMD-Bug-Reporter-Plus-Linux.deb
```

Open **AMD Bug Reporter+** from your applications menu. The package uses the system’s Python and GTK libraries. To upgrade, install the newer package the same way. The app never writes to the system installation.

## Run the portable file

[Download the portable app](https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/latest/download/AMD-Bug-Reporter-Plus-Linux.pyz). Use Python 3.10 or newer with GTK 3 and PyGObject. On Ubuntu and Debian, the desktop dependencies are `python3-gi` and `gir1.2-gtk-3.0`.

```sh
/usr/bin/python3 AMD-Bug-Reporter-Plus-Linux.pyz
```

Add `--demo` for offline sample data or `--once` to print reports in the terminal without saving anything. The terminal mode needs only Python and journalctl. The installed command is `amd-bug-reporter-plus`.

## Keep monitoring in the background

Click **☰** or the tray icon to pause, resume or quit. By default, closing the window leaves a tray icon. On desktops without a usable notification area, the app minimizes instead. The menu also lets you make the close button quit the app. Pausing skips events until you resume.

Select a language at the bottom of the window, or choose **Linux** to follow your desktop language.

## If the history is empty

The app needs read access to kernel entries in the systemd journal. To check access as your regular user, run `journalctl --system _TRANSPORT=kernel -n 1 --no-pager`. If access is restricted, ask your system administrator about journal permissions. Avoid running the desktop app as root.

On launch the app looks back seven days, including earlier boots if the journal still has them. It checks every 20 seconds while active. It only recognizes messages explicitly associated with AMDGPU. A freeze that leaves no log entry cannot appear.

## Before you share

**Copy report** includes times and recognized symptoms. **Open AMDGPU issues** opens the [public driver tracker](https://gitlab.freedesktop.org/drm/amd/-/issues). Review and paste the text yourself. No issue is submitted automatically. Use **Report a bug** for problems with this app.

Local history lives in `$XDG_STATE_HOME/sentinelle/history.json` or `~/.local/state/sentinelle/history.json`. It keeps up to 5,000 signals for 30 days, including timestamps, categories, queue types and shortened hashes used to separate GPUs and boots. Raw messages, process names, command lines and hardware addresses are omitted.

The timeline shows repeated timeouts and groups a reset with its outcome. An unnumbered message stays separate if it could belong to two cards. The app reads up to 12 pages of 5,000 journal lines per scan. A partial-read warning means older events may be missing. If the history cannot be parsed, monitoring pauses. Resuming preserves the old file as a local backup before saving a new history.

The portable file checks GitHub daily when it is writable, owned by your user and OpenSSL is available. You can turn this off in **What’s new?**. It verifies the signature and version, then tests the new file before and after replacement. A failed second startup check restores the previous file. The [release page](https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/latest) also provides checksums and signatures.

## Build and test

From the repository root, run `python3 linux/build.py` and `python3 linux/test_linux.py`. The packaged files appear under `bin/linux`. The Ubuntu workflow also installs the Debian package, reads a synthetic systemd journal and exercises the GTK interface in a virtual display.
