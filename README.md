<p align="center">
  <img src="docs/icone.png" width="70" height="70" alt="">
</p>
<h1 align="center">Sentinelle</h1>
<p align="center">Find out what Windows recorded when your Radeon driver stopped responding.</p>
<p align="center">
  <a href="https://github.com/saliox/Sentinelle/releases/latest/download/Sentinelle-Windows-x64.zip"><strong>Download for Windows x64</strong></a>
  &nbsp; · &nbsp; <a href="CHANGELOG.md">What's new</a>
  &nbsp; · &nbsp; <a href="https://github.com/saliox/Sentinelle/issues/new?template=bug.yml">Report a bug</a>
</p>

Your game freezes. The screen goes black for a few seconds, then comes back. By the time you open the AMD report form, you’re trying to remember what happened and when.

Sentinelle looks for AMD-related events in Windows, groups entries from the same incident and writes a report you can copy. For example, `0x141` means the graphics engine took too long to respond. That alone can’t tell you whether the card is faulty.

![Sentinelle showing a GPU timeout and five sample incidents](docs/tableau.png)

## Get started

1. Extract the ZIP and open **Sentinelle.exe** on Windows 10 or 11 x64 with .NET Framework 4.8. If you’re upgrading, quit the old version first.
2. Sentinelle follows your Windows display language. Use **Language** to change it.
3. Select an incident and choose **Copy report**. To send it yourself, choose **Open AMD tool**.

## What leaves my PC?

**Reports stay local by default.** If you enable automatic reporting, AMD’s tool sends eligible Radeon incidents along with system and driver details.

Sentinelle checks GitHub daily for signed updates and installs them when you quit. You can turn this off under **What’s new?** GitHub receives no crash reports.

[How detection works](docs/audit.md) · [Free to use and share, resale prohibited](LICENSE) · Independent of AMD
