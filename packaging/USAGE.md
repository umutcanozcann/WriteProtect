# WriteProtect 3.0.2

**Before upgrading** Finish open work. Trust records from 1.2 have no Windows UniqueId field. They stay in the list, but until you choose “Trust drive” again, eligible connected USB disks are put under protection. A manual ON stays in effect after re-plugging and after a service restart within the same Windows boot. You can explicitly remove it with OFF.

**Scope** Protection shows the latest verification of the Windows disk and file system state. Write-free access from the moment of insertion, raw protocol blocking, or protection of new disks while the service is not running is not guaranteed.

Per-drive USB write protection for Windows 10/11 x64 and .NET Framework 4.8. An automatic Windows service runs in the background, and a system tray interface runs in the user session.

## Interface language

The interface is available in Turkish and English. The installer language becomes the default for all users. Each user can switch with the **🌐 English / 🌐 Türkçe** button in the window header, or from the tray menu under **Language / Dil**. The choice is saved per user (`HKCU\Software\WriteProtect\Language`) and needs no administrator approval. The service log (`events.jsonl`) and the internal state codes remain in Turkish.

## Update check

The tray application checks the latest release in the `github.com/umutcanozcann/WriteProtect` repository at every start (including sign-in) and then once a day. If a newer version exists, a **⬇ Version x.y.z available** button and a window listing what changed appear; **Download from GitHub** opens the release page. The program never downloads or installs anything by itself. Manual check: tray menu → **Check for updates**. The request goes only to GitHub's public API; no user or disk information is sent. To turn it off on a computer that must not go online, set `UpdateCheck` = 0 (DWORD) under `HKLM\SOFTWARE\WriteProtectGuard` as administrator.

## Intended behaviour

| Action | Current connection | On re-plug / PC startup |
|---|---|---|
| New, untrusted disk | Protection ON automatically | Protection ON automatically |
| Protection OFF on the drive card | Write access with no time limit | Protected again |
| Protection ON on the drive card | Write protected | Protected unless trusted |
| Trust drive | Writable; a persistent record is created | Writable automatically |
| Remove trust | Record deleted, protected immediately | Protected |

There is no timed permission. Write access granted to one disk does not change the protection of other disks. A manual ON on a trusted disk is kept for the same Windows boot. To start it protected again permanently, use Remove trust.

## Installation and use

1. Run `WriteProtect-Setup.exe`, choose the language, and approve the Windows UAC prompt. Alternatively, extract the package to a folder and run `Kur.cmd`.
2. The service starts automatically. At first installation, eligible USB disks that are connected and have no trust record are also put under protection.
3. Use the **Protection ON**, **Protection OFF** or **Trust drive** button on a drive's card. The same actions are available for each disk in the tray icon's right-click menu.
4. The **Trusted drives** window can also remove the persistent record of disks that are not connected.

Installation: `%ProgramFiles%\WriteProtect`. Service: `WriteProtectGuard`. Closing the window minimizes it to the tray; exiting the interface does not stop the service. Setting changes require an administrator UAC approval. The product appears in Windows **Apps** (Installed apps) and can be removed from there.

The trust records are in `%ProgramData%\WriteProtectGuard\trusted.json`. They survive computer and service restarts. A manual OFF on a normal disk applies only to the current service/device connection; if the service restarts, the disk starts protected again.

## New USB shield (experimental)

Off by default; turn it on with the **🛡 USB shield** button in the header. While on, Windows installs no driver for a USB storage device (HDD, SSD, flash drive, card reader) connected for the first time; no disk is created and no disk command reaches it. Devices already known are not affected. A device without a serial number may count as new on another USB port.

- **Use original driver:** the disk opens with its own driver at full speed and stays that way on later connections. At that moment Windows may write to the disk before protection takes effect; do not allow this for an evidence disk.
- **Open read-only:** if `usbipd-win` and `usbip-win2` (`C:\Program Files\USBip`) are installed, the disk opens as "HopeTech Protected Device - …". Windows' own commands are not passed on; the disk receives only the read and identification commands the program builds. It is slower. Composite devices, multi-slot card readers and UASP-only disks are not supported; they stay blocked.
- If the service stops, a read-only disk disappears rather than becoming writable; new disks stay blocked.
- Turning the shield off or uninstalling removes the policy and returns taken-over disks to their original driver. The shield does not turn on if the computer has an organizational device installation policy.

The shield uses Windows' device installation restriction (`USB\Class_08`). A program with administrator rights can remove it. It does not replace a hardware write blocker.

## Daily self test

If `usbip-win2` is installed, once a day the service connects a brand-new virtual USB disk whose contents are in memory and counts the commands that reach it. Real disks are not touched. The result appears in the middle of the screen:

- **Your system is safe:** the shield is on, no command reached the disk, and a write was refused on a second disk opened read-only.
- **New disks are not protected at first contact:** the shield is off; the number of writes sent by Windows is shown, if any.
- **Security test failed / could not be completed:** the result does not count as safe.

You can turn it off in the same window or run it with **Test now**. Last result: `%ProgramData%\WriteProtectGuard\selftest.json`.

## "Drive in use" warning

A drive with open files cannot be safely remounted read-only and shows **PROTECTION INCOMPLETE**. In this state the disk is locked while the file system may still look writable; do not write data to it until the warning clears. If it is your own drive, press **Trust drive**: it becomes writable and the warning clears. To make it read-only, press **Protection ON**; if the drive is still in use, you are asked before protection is forced. Forced protection writes pending data to the disk, closes open files, takes the drive offline briefly and remounts it read-only.

## Eject and force eject

**⏏ Eject** on the drive card first asks Windows for a safe eject; if a file is open, nothing is closed. If the drive is in use, you are asked before it is forced (the default answer is No); the window lists the blocking programs with their PID. If the blocker is **System**, network shares on the disk are shown as a possible cause. The tray menu has **Eject USB** and **Force eject USB…** for each disk.

Force eject writes cached data to the disk, dismounts the volumes despite open files, takes the disk offline temporarily and ejects the device (it opens normally when reconnected; if ejecting fails, the disk is brought back online). If the disk has a network share, computers connected to it also lose access. Unsaved changes in programs are lost and a copy in progress is left incomplete. If cached data cannot be written, or Windows still will not release the device, the operation is shown as failed; do not unplug the drive in that case. If another disk is attached to the same USB device (for example a dual-bay enclosure), nothing is done. System and internal disks cannot be ejected. The trust record does not change. To use an ejected drive again, unplug and reconnect it.

## Drive identity and scope

Persistent trust is not stored by drive letter or disk number. Windows UniqueId, serial number, model and capacity are checked together; the record still matches if the USB port or the letter changes. If the serial number is insufficient, persistent trust is disabled. If several disks reporting the same identity are connected at the same time, automatic trust is not applied. Changing a USB bridge/enclosure that alters the device identity may require defining trust again. This matching is not cryptographic device authentication; 'trusted' is only a preference for automatic write access.

The scope is USB mass storage devices: flash drives and USB HDD/SSD. Internal SATA/NVMe, boot/system disks, and disks holding the page file or the application/data folder are never modified. Non-USB eSATA/Thunderbolt, RAID, network drives and MTP phones are out of scope. Windows running from USB is not supported.

**Protection OFF / Trust drive** explicitly requests removal of the software read-only attribute on the selected disk; this also applies to a disk on which the attribute was set beforehand. If writing cannot be enabled because of a hardware switch, organizational policy, BitLocker or a device error, a failure is shown. The existing lock of a disk that was only plugged in, with no action selected, is not removed.

## Technical limits

Version 1.1 and later do not enable the global write policy that blocks all USB devices; otherwise separate write access could not be given to a trusted disk. If 1.0 was installed before, only the policy values backed up by that version are restored, once. The global policy of another application or of an organization is not overridden; a conflict is shown as a status. If the old policy is cached by the driver, a reconnect/restart may be required.

The service listens to Windows PnP device connection events and also rescans two seconds after each scan. It applies a temporary read-only attribute with `IOCTL_DISK_SET_DISK_ATTRIBUTES`, and verifies it by reading back the attribute and the result of `IOCTL_DISK_IS_WRITABLE`. It does not write content files or format. It takes the disk offline temporarily only during force eject or forced protection, after your approval.

**Protection of a new disk is applied after the service detects the device.** There may be a writable interval between connection and detection/application. There is no zero-write guarantee for writes before the service starts at Windows startup, for disks plugged in while the service is stopped, or for the behaviour of every device. This is not a hardware forensic write blocker or a kernel filter driver. The on-screen verification is an operating system query, not a write attempt. An end-to-end blocking test must be done separately on a test USB drive.

When the service stops, it does not change the current drive states. The SCM applies 5/5/10-second restart recovery after an unexpected exit. The restarted service loads the persistent trust list. The interface does not show a verification older than 20 seconds as current.

## Log, verification and removal

Log: `%ProgramData%\WriteProtectGuard\events.jsonl` (5 MiB + one previous file). Disk contents are not recorded. Only SYSTEM/administrators can write to the program and settings files. A random operation identifier is used per connection; a command chosen from an old list for a removed disk is not applied to a disk that took the same number.

Status check:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "$env:ProgramFiles\WriteProtect\Verify-Service.ps1"
```

To test real service crash recovery in an administrator PowerShell, add `-CrashRecovery` to the same command. The test only terminates the WriteProtect process; it does not write files to a physical disk. If manual write access is enabled on a normal disk, turn it off first; a service restart resets that permission.

Removal (Windows **Apps** or `Kaldir.cmd`): stops the service, removes the connected disk locks that the application itself set, and deletes its trust records and startup entry. Locks of disks that were locked beforehand and not unlocked by the user are not removed. Logs are kept. If restoring fails, the service registration/backups are not deleted.

`Uninstall.ps1 -KeepProtection` leaves the current disk locks and settings records in place; the service that would protect newly plugged disks no longer runs.

## References

- [Microsoft: Device connection notifications](https://learn.microsoft.com/en-us/windows/win32/api/cfgmgr32/ns-cfgmgr32-cm_notify_filter)
- [Microsoft: Setting disk attributes](https://learn.microsoft.com/en-us/windows/win32/api/winioctl/ni-winioctl-ioctl_disk_set_disk_attributes)
- [Microsoft: Writability query](https://learn.microsoft.com/en-us/windows/win32/api/winioctl/ni-winioctl-ioctl_disk_is_writable)

## 1.2: NTFS protection fix

The disk's read-only flag alone is not considered sufficient. `GetVolumeInformation / FILE_READ_ONLY_VOLUME` is also checked on every mounted file system volume. If the physical disk is read-only but NTFS is still ReadWrite, the screen shows **PROTECTION INCOMPLETE**.

For an ON/OFF transition, the volume GUID paths of the selected disk are matched with the physical disk extents. When protection is turned on, all related volumes are first safely locked with `FSCTL_LOCK_VOLUME`, the file systems are dismounted under the lock, and then the disk attribute is set. After the locks are released, the remounted file systems are queried. If a lock cannot be obtained, no forced dismount is done automatically; close the open files, or approve forced protection when asked. When protection is turned on, a partial block at disk level is kept; the application does not silently turn it off to complete pending writes. Locking may flush cached writes made before the protection change to the disk. For this reason, the method is not a zero-write guarantee from the first moment.

Protection OFF is an explicit write permission: first the disk lock is removed; if the file system is still read-only, a safe remount is applied. With a disk read-only / NTFS writable mismatch left over from an old version, pending writes may also block the safe lock. In such a case, do OFF and then ON only on a disk you have allowed to be written; heed the on-screen warning until protection is complete.

This check verifies the state of the file system. An end-to-end test is done separately, only on a test drive the user designates.

- [Microsoft: Safe volume lock and cache behaviour](https://learn.microsoft.com/en-us/windows/win32/api/winioctl/ni-winioctl-fsctl_lock_volume)
- [Microsoft: File system read-only flag](https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getvolumeinformationw)
