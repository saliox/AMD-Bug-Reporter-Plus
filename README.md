<p align="center">
  <img src="docs/icone.png" width="70" height="70" alt="">
</p>
<h1 align="center">AMD Bug Reporter+</h1>
<p align="center">An independent, free app for Windows and Linux. Unaffiliated with AMD.</p>
<p align="center">
  <a href="https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/latest/download/AMD-Bug-Reporter-Plus-Windows-x64.zip"><strong>Windows x64</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/latest/download/AMD-Bug-Reporter-Plus-Linux.deb"><strong>Ubuntu / Debian</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/saliox/AMD-Bug-Reporter-Plus/releases/latest/download/AMD-Bug-Reporter-Plus-Linux.pyz"><strong>Linux portable</strong></a>
</p>

Your screen goes black for a few seconds. The game closes. What do you put in the bug report?

AMD Bug Reporter+ finds the errors your system recorded, groups related entries and puts them in a report you can copy. For example, you might see that the GPU stopped responding at 16:25 and recovered four seconds later. That’s useful evidence even if the cause is still unknown.

| Windows | Linux |
| --- | --- |
| [![Windows example showing a Radeon timeout](docs/tableau.png)](docs/tableau.png) | [![Linux example showing an AMDGPU timeout and recovery](docs/linux.png)](docs/linux.png) |

### Get started

- **Windows 10 or 11** — Extract the ZIP and open `AMD Bug Reporter+.exe`. Requires .NET Framework 4.8.
- **Linux** — Install the `.deb` or follow the [portable instructions](linux/README.md). The app reads AMDGPU events from the systemd journal.

Choose an incident and select **Copy report**. Closing the window keeps monitoring active by default. Click the tray icon or **☰** to pause, resume or quit.

On Windows, select **Prefill AMD form** on a supported Radeon incident to prepare a draft in AMD’s tool. It fills in what Windows recorded and flags missing details. Review the driver history and add anything you remember before sending. Prefilling alone never submits the report.

**Reports stay local by default.** On Windows, you can opt into automatic reporting through AMD’s tool. On Linux, you decide what to paste into the public AMDGPU tracker.

Windows may ask you to approve AMD’s tool before it can send a report. A report is marked **Confirmed** only when AMD’s tool explicitly acknowledges it.

[What’s new](CHANGELOG.md) · [Report an app bug](https://github.com/saliox/AMD-Bug-Reporter-Plus/issues/new?template=bug.yml) · [Privacy and updates](docs/audit.md) · [License](LICENSE)
