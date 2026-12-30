# What's new in AMD Bug Reporter+

## [1.5.3](https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/tag/v1.5.3)

**Windows** can prefill AMD’s form for a selected Radeon incident. The app checks the selected symptom and driver, preserves existing drafts and distinguishes a draft that is still open from a confirmed submission. If a submission is uncertain, it stays locked against automatic retries.

AMD's search box filters the application list. The app now selects **Other Application** and enters the name in the separate field that appears. Windows may ask you to approve AMD’s tool before the report can leave your PC. The app waits for AMD's reply without approving that prompt for you.

**Linux** includes the updated language files. Reporting on Linux remains manual.

## [1.5.2](https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/tag/v1.5.2)

**Windows** keeps canceled reports on your PC after a pause. It recognizes repeat reports for the same blue screen when a precise minidump is available. Late evidence can stop a queued report, and ambiguous replies from AMD no longer count as confirmation. Pending reports from earlier versions stay local when you upgrade. Your automatic reporting preference still applies to new eligible incidents.

**Linux** shows repeated timeouts and distinguishes a GPU reset in progress from a completed recovery. Large journals are read in pages. The portable updater restores the previous file if the installed copy fails its startup check.

On both platforms, an unreadable history file is preserved and monitoring pauses for review. No manual report is submitted for you on Linux.

## [1.5.1](https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/tag/v1.5.1)

The GitHub repository and Windows download now match the app name. For a fresh install, open `AMD Bug Reporter+.exe`. Automatic updates keep existing file paths, shortcuts, settings and incident history.

## [1.5.0](https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/tag/v1.5.0)

Windows users keep their existing settings, history and update channel. The app is independent of AMD.

- **Linux is here.** Install the Debian package or download a portable Python app. Group AMDGPU timeouts, resets, memory faults and driver failures into a report. [See the Linux guide](linux/README.md).
- **Close the window and keep monitoring.** Click the icon near the clock or use **☰** to open the app, pause monitoring, change how the close button works or quit. If your Linux desktop has no tray, the app minimizes.
- **Pause without backfilling.** The app remembers your choice after a restart. Incidents during a pause stay out of the history. On Windows, queued reports stay local when you pause, and your automatic reporting preference is preserved.
- **Choose your language.** All 13 language options are available on both platforms.

| What's new and updates | Report a bug |
| --- | --- |
| ![Windows release notes and automatic updates](docs/news.png) | ![Before opening a public GitHub issue](docs/feedback.png) |

## [1.4.0](https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/tag/v1.4.0)

The app started following the Windows display language. This release added signed updates, offline release notes and a public GitHub issue form that only pre-fills the app version.

Available languages include English, French, German, Spanish, Italian, Portuguese, Dutch, Polish, Russian, Japanese, Korean, Simplified Chinese and Traditional Chinese.

## [1.3.0](https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/tag/v1.3.0)

First public Windows release. Review incidents recorded by Windows, copy a report or enable automatic reporting for eligible Radeon incidents.
