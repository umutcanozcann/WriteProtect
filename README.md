# WriteProtect

**Per-drive USB write protection for Windows 10/11 x64.** New USB disks become read-only automatically, each drive is switched and ejected from its own card, and drives you trust start writable at boot.

![The WriteProtect window: one card per USB drive with Protection ON / Protection OFF / Remove trust / Eject](docs/img/main-window-en.png)

WriteProtect has two parts: a Windows service (`WriteProtectGuard`) that runs in the background, and a system tray application in the user session. The interface is in English and Turkish.

> **Not a hardware forensic write blocker.** WriteProtect is not a kernel filter driver. A new disk is protected after the service detects it, so there is no zero-write guarantee for the moment of first connection, for disks plugged in while the service is stopped, or before the service starts at Windows startup. The optional [USB shield](#new-usb-shield-experimental) narrows this gap, but it is experimental and does not replace a hardware write blocker either.

## Download

Get the latest build from [Releases](https://github.com/umutcanozcann/WriteProtect/releases/latest):

| File | Purpose |
|---|---|
| `WriteProtect-<version>-Setup.exe` | Installer (recommended): language choice, upgrade, silent install with `--quiet --lang tr\|en` |
| `WriteProtect-<version>-win-x64.zip` | The same package for manual installation (`Kur.cmd`) |
| `SHA256SUMS.txt` | SHA-256 of the two files above |

The executables are not code-signed, so Windows SmartScreen may warn. Check the download against `SHA256SUMS.txt`:

```powershell
Get-FileHash .\WriteProtect-3.0.1-Setup.exe -Algorithm SHA256
```

**Use 1.4.5 or later.** Version 1.3.1 cannot be installed on Windows with a Turkish regional format ("Invalid package manifest").

Requirements: Windows 10 or 11 x64 and .NET Framework 4.8 (included in current Windows). Installation needs administrator approval.

![Setup: interface language, the note about connected USB disks, and the Update button](docs/img/setup-en.png)

## How it works

| Action | Current connection | On re-plug / PC startup |
|---|---|---|
| New, untrusted disk | Protection ON automatically | Protection ON automatically |
| Protection OFF on the drive card | Writable, no time limit | Protected again |
| Protection ON on the drive card | Write protected | Protected unless trusted |
| Trust drive | Writable; a persistent record is created | Writable automatically |
| Remove trust | Record deleted, protected immediately | Protected |
| Eject | Safe eject; forced only with your approval | As above, after unplugging and reconnecting |

* **Right after installation**, connected USB disks without a trust record are made read-only. Close open files first.
* **Scope:** USB mass storage (flash drives, USB HDD/SSD). Internal SATA/NVMe disks, the boot/system disk and disks holding the page file are never modified. eSATA/Thunderbolt, RAID, network drives and MTP phones are out of scope.
* **Drive identity:** trust is not stored by drive letter. Windows UniqueId, serial number, model and capacity are checked together. A disk with an insufficient serial number cannot be trusted. This is not cryptographic device authentication.
* **Mechanism:** the service listens to Windows device events, sets the read-only disk attribute with `IOCTL_DISK_SET_DISK_ATTRIBUTES` and reads it back together with `IOCTL_DISK_IS_WRITABLE`. It does not write files or format disks. Only a forced action, which you approve, takes a disk offline temporarily.

## New USB shield (experimental)

Off by default; turn it on with the **USB shield** button in the header.

![USB shield and daily test settings](docs/img/shield-settings-en.png)

* While the shield is on, Windows installs no driver for a USB storage device connected for the first time, so no disk command reaches it until you decide. Devices already known to the computer are not affected.
* **Use original driver** opens the disk at full speed. Windows may write to it before protection takes effect; do not allow this for an evidence disk.
* **Open read-only** presents the disk as "HopeTech Protected Device - …" and passes only read and identification commands to it. It needs two separate third-party programs that are **not included**: [usbipd-win](https://github.com/dorssel/usbipd-win) and [usbip-win2](https://github.com/vadimgrn/usbip-win2). Blocking alone needs neither. A disk opened this way runs slower.
* **Daily self test** (needs usbip-win2): once a day the service connects a virtual USB disk, counts the commands that reach it and shows the result. Real disks are not touched.
* The shield uses Windows' device installation policy. A program with administrator rights can remove it, and it does not turn on if an organization already set such a policy.
* **Tested** on Windows 11 with virtual disks and one real USB flash drive (SanDisk, 16 GB): all 16 low-level write commands sent to it, bypassing the file system, were refused. Multi-slot card readers, UASP disks, 4K-sector disks and disks over 2 TB have not been tested. Details: [`VALIDATION.md`](VALIDATION.md).

## Eject and drives in use

* **Eject** asks Windows for a safe eject first; no open file is closed. If the drive is in use, WriteProtect asks before it forces the eject, and lists the blocking programs with their PID when Windows recorded them.
* **Protection ON for a drive in use** can also be forced with your approval. This is new and has been tested with simulated storage only, not yet on a real disk: try it first on a drive without important data.
* **Forcing closes open files; unsaved changes are lost** and a running copy stays incomplete. If the operation is shown as failed, do not unplug the drive.
* Nothing is ejected if another disk is attached to the same USB device. System and internal disks cannot be ejected.

Full usage notes ship with the program: [`packaging/USAGE.md`](packaging/USAGE.md) (English) and [`packaging/KULLANIM.md`](packaging/KULLANIM.md) (Turkish). Test results: [`VALIDATION.md`](VALIDATION.md).

## Update check

At every start and once a day, the tray application reads the latest release of this repository from GitHub's public API. If a newer version exists, it shows what changed and a button that opens the release page. It never downloads or installs anything by itself, and it sends no user or disk information. To turn it off, set `UpdateCheck` = 0 (DWORD) under `HKLM\SOFTWARE\WriteProtectGuard`.

## Files and logs

* Program: `%ProgramFiles%\WriteProtect` · service: `WriteProtectGuard`
* Trust records: `%ProgramData%\WriteProtectGuard\trusted.json`
* Log: `%ProgramData%\WriteProtectGuard\events.jsonl` (no disk contents are recorded)
* Uninstall from Windows **Apps**, or with `Kaldir.cmd` from the package.

## Building

Needs Visual Studio Build Tools (MSBuild) and the .NET Framework 4.8 targeting pack.

```powershell
.\Build.ps1          # builds dist\ and the single-file Setup.exe in releases\
.\Test.ps1           # runs the C# tests
```

## Repository layout

```
src/         service, tray application, USB shield, USB eject, update check (C#)
assets/      application icon
setup/       single-file installer
packaging/   install/uninstall scripts and usage notes
tests/       C# tests
```

## License

Proprietary, all rights reserved. The source code is published so that it can be read and reviewed; see [LICENSE](LICENSE). Official builds are available from the Releases page and from [hopetech.tr](https://hopetech.tr).

usbipd-win and usbip-win2 are separate third-party projects under their own licenses; WriteProtect neither includes nor links to them; it only runs their command-line tools if you have installed them yourself.

Windows is a trademark of the Microsoft group of companies. WriteProtect is an independent project and is not affiliated with Microsoft.
