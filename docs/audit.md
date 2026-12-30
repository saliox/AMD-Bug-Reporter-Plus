# Detection and privacy on Windows

For Linux, see [AMDGPU monitoring, history and updates](../linux/README.md).

A Windows event can show that a graphics engine stopped responding. It rarely tells you why. AMD Bug Reporter+ groups related events and shows the evidence it found. If a hard freeze leaves no record, there may be nothing to show.

## Which incidents appear?

| What happened | Evidence AMD Bug Reporter+ looks for |
| --- | --- |
| A Radeon driver timed out or recovered | LiveKernelEvent 0x117, 0x141, 0x142, 0x187 or 0x1B0 in a Radeon context, or Display 4101 naming a Radeon driver |
| A program crashed or stopped responding | Application Error 1000, Application Hang 1002 or Windows Error Reporting 1001 with a recognized AMD app or module |
| Windows stopped unexpectedly | A graphics-related stop code with enough evidence to associate it with Radeon |
| A black screen or graphics diagnostic was recorded | Codes 0x193, 0x1A8, 0x1B8 or 0x21C8, or another diagnostic naming an AMD driver |
| Windows reported a hardware error | Specific WHEA 17, 18 or 19 events involving an AMD PCI Express device or processor |
| A service, installation or device failed | Selected AMD services, MsiInstaller 11708 for an AMD product or Kernel-PnP 411 for an AMD display device |

On a system with multiple GPU brands, a generic graphics error is insufficient. A sudden shutdown alone is also insufficient. A game crash with no evidence of an AMD component is ignored.

![A sample chipset installation failure kept for local review](diagnostic.png)

## Reporting and privacy

- Reports are local by default. Enabling automatic reporting applies to future eligible Radeon incidents. CPU, chipset, Ryzen Master, installation and inconclusive diagnostics stay local.
- The separate [AMD Bug Report Tool](https://www.amd.com/en/resources/support-articles/faqs/AMDBRT.html) adds system information. AMD Bug Reporter+ recognizes French and English controls in that tool. If it cannot verify the tool or its fields, it stops. You can still copy the report.
- AMD Bug Reporter+ records an attempt before clicking Send. An ambiguous response is left unconfirmed and is never retried automatically. This protects against repeat attempts after a restart. AMD Bug Reporter+ cannot see reports sent manually or independently verify delivery to AMD.
- **Report a bug** opens a public form for problems with AMD Bug Reporter+. It passes only the application version. Review anything you write before posting.

## When evidence arrives late

On Windows, the application picker is a search field. AMD Bug Reporter+ selects **Other Application** and verifies the separate name field before submitting. If the driver cannot be verified, automatic submission stops. A manual draft can still be reviewed. Windows may require approval on the secure desktop.

AMD Bug Reporter+ watches the submission window for up to six minutes when it detects processing. If the wait ends without an explicit confirmation, check AMD's window. The lock stays in place even after a restart.

Reports waiting in a pre-1.5.2 queue stay on this PC after upgrading. Your previous choice for new reports is kept. Pausing permanently removes queued reports from automatic submission. After you resume, new events cannot reactivate those reports. A later Windows record can move a queued incident to local review if it predates your consent. If Windows supplies only a minute timestamp, the app uses the beginning of that minute.

A repeated blue screen with the same stop code and precise minidump name counts only once while its identifier is retained. Without a common identifier, different publications can still be hard to correlate. A new signal close to an attempted report is recorded separately for local review. The 200-item history limit does not remove pending work.

If Windows cannot finish saving a pause or revocation after recording the interruption marker, monitoring starts paused and reporting is disabled. A damaged history file is backed up alongside the original location before starting a fresh paused profile. Keep backups private.

## How updates work

AMD Bug Reporter+ checks the public GitHub release page through its API. These requests expose the usual connection information, including your IP address. AMD Bug Reporter+ sends no incident data, account information or device identifiers. Switch off **Automatic updates from GitHub** in **What’s new?** for manual checks only.

Only a newer stable version is eligible. The updater verifies a detached RSA/SHA-256 signature with the public key built into AMD Bug Reporter+, checks the ZIP contents and compares the executable version with the release tag. The ZIP signature is separate from Windows Authenticode. The executable itself is unsigned.

Updates require a writable local folder and the installed filename `AMD Bug Reporter+.exe`. Upgrades keep the existing executable path so shortcuts still work. The app waits for ongoing work to finish, saves the current profile and replaces only the executable after exit. A startup check opens the new interface without loading the user profile. If that check fails, the updater attempts to restore the previous executable. By default the close button leaves the app running near the clock. Use **☰** to change this or **Quit** to exit. If you pause monitoring, pending reports are kept local and events during the pause are skipped. A submission already sent cannot be recalled.

## Build and test

Use Windows x64, .NET Framework 4.8 and a .NET SDK with a C# 10 compiler. From the project folder in PowerShell, run

```powershell
.\Construire.ps1
.\Construire.ps1 -Tests
.\bin\Verifier.exe
```

The standard suite runs offline with synthetic events, simulated AMD forms and a temporary update key. A live AMD submission is excluded from the test build. These checks do not cover every driver, hardware combination or failure during a power outage.

The standard build produces `AMD Bug Reporter+.exe`. To support users upgrading directly from 1.4.0 or 1.5.0, maintainers also build with `./Construire.ps1 -Compatibilite` and sign the legacy ZIP separately. Those versions require the original archive name and executable metadata. Both builds fetch subsequent updates from the new repository.

Use `Verifier.exe --captures` to render the sample windows directly, or `Verifier.exe --github` to check the public release without installing it. To verify a packaged build against your local executable, run `Verifier.exe --archive <folder>` with the ZIP and its matching `.sig` file in that folder.
