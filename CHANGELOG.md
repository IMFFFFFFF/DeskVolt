# Changelog

## v1.0.7 (2026-12-09)
- Added optional **Windows Auto-Start** (`开机自启`, off by default) under **Settings → 启动与托盘** (`StartupManager.cs`, `Program.cs`, `MainWindow.cs`, `ui.xaml`):
  - Registers `"<exe>" --autostart` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` without requiring administrator rights or UAC elevation, safely handling spaces and non-ASCII paths.
  - Supports zero-flash silent launch (`--autostart` / `--minimized`) directly into the system tray and taskbar battery strip without popping the main window or startup hint balloon; automatically falls back to showing the main window if the tray is disabled, low-integrity, or unavailable after retries.
  - Detects moved portable executables (`OtherPath`, never silently overwriting) and Windows Task Manager disabled states (`StartupApproved\Run`), clearing the disabled marker when re-enabled.
  - Strips `--autostart` / `--minimized` when restarting as administrator so manual elevation always opens the main window.
- Fixed **self-test isolation** for user-customized device names (`Models.cs`, `SelfTest.cs`): `--selftest` now suppresses local `HKCU\Software\DeskVolt\CustomNames` lookups during model-naming checks without altering user settings.
- Added 7 unit tests covering auto-start command-line quoting, path extraction/matching, `StartupApproved` disabled-byte parsing, flag stripping, silent-launch fallback policy, and status hints (`209 / 209` self-tests).

## v1.0.6 (2026-12-09)
- Fixed **HID overlapped async buffer pinning** (`NativeMethods.cs`): pinned all managed input/output `byte[]` buffers via `GCHandle(..., Pinned)` and allocated unmanaged `OVERLAPPED` structures across `Read`, `Write`, and `Ioctl`, releasing them only after Windows confirms completion or cancellation via `CancelIoEx` + `GetOverlappedResult(..., true)`. Prevents rare corrupted readings or crashes during background GC compaction.
- Fixed **BLE GATT battery refresh flags & stale-cache handling** (`BluetoothGatt.cs`, `Scanner.cs`, `MainWindow.cs`, `BatteryCache.cs`, `DeviceHistory.cs`, `DeviceCardBuilder.cs`):
  - Replaced mistaken `0x02` (`CONNECTION_AUTHENTICATED`) with Windows SDK `0x04` (`FORCE_READ_FROM_DEVICE`) and `0x08` (`FORCE_READ_FROM_CACHE`).
  - Manual refresh triggers a timeout-isolated (1.5s) live `0x04` device read with graceful fallback to `0x08` cached readings marked as 「上次读数」 (`FromCache = true`); background polling throttles live GATT reads to avoid blocking scans or waking sleeping BLE devices.
  - Prevented `FromCache` readings from overwriting real timestamps in `BatteryCache` or refreshing `LastSeen` in `DeviceHistory`, and aligned dashboard status badges with tray/taskbar indicators.
- Unified **atomic persistence** across all local storage files (`AtomicFile.cs`): writes to a unique same-directory `.tmp` file with `Flush(true)` and bounded retry `File.Replace` / `File.Move`, now covering `BatteryCache`, `DeviceHistory`, `ChargeHistory` (with thread-safety lock, dirty tracking, and exit `Flush`), and `BatteryUsage`.
- Added **MCHOSE Protocol V2 (`0x4D` over `0xFF80:0x0001`)** support in `MchoseKeyboardProtocol` for shared `3837:1015` 2.4G receivers (**MCHOSE K87 V3 / G87 V3**, read-only `0x0904` battery + `0x0900` device-info queries over Interrupt-OUT).
- Added **shared OEM Feature `0x0C 0x01 0x20 0x00` 2.4G mouse protocol** (`Feature0C20MouseProtocol`, 33-byte Feature Report over `0xFF00:0x0001`) covering `248D:5B5F/5B5E` (**MECHREVO M510 / 耀·M510**, **AULA SC580se**, and sibling OEM mice) and `248A:5B2F/5B2E` (**Delux M800 Pro**), with generic parsing and zero-payload echo rejection.
- Added 33 unit tests covering MCHOSE V2, OEM Feature `0x0C/0x20`, `OVERLAPPED` ABI layout, BLE GATT refresh/fallback policies, `BatteryCache` stale-cache isolation, and `AtomicFile` replacement/lock safety (`202 / 202` self-tests).

## v1.0.5 (2026-12-07)
- Fixed **diagnostic copy failure (`CLIPBRD_E_CANT_OPEN`)**: replaced single-shot WPF `Clipboard.SetText` with a pure Win32 Unicode clipboard writer featuring 8 short retries, a `Clipboard.SetDataObject` fallback, and automatic fallback export to `%LOCALAPPDATA%\DeskVolt\logs\diagnostics.txt`. Clicking "复制诊断信息" while filtering now exports only the matched devices.
- Added **MCHOSE wireless keyboard 2.4G protocols** (`MchoseKeyboardProtocol`, strictly VID:PID + collection whitelisted):
  - `0xFF02:0x0002` 20-byte additive-checksum Output Report (`13 4A 01`) for **G87 V2** (`3837:201B`), **G87 / K87** (`41E4:2001`), and **G98 Pro** (`41E4:2004`).
  - M HUB **GLW** 64-byte read block (`55 05`) for shared `3837:3033` receivers (**G87 V2 / G75 V2 / K87S / K99 V3**).
- Added **SONiX / AULA / AJAZZ `20 01` read-only 2.4G keyboard protocol** (`Sonix2001KeyboardProtocol`, 33-byte Output Report over `0xFF60:0x0061`) covering `0C45:FEFE` (AULA / AJAZZ / EWEADN), `05AC:024F` (F108 Pro product-matched), and candidate `362D:D101` (`Wireless Link`, silent no-op when unsupported).
- Added 18 unit tests covering both MCHOSE keyboard protocols, `20 01` framing/parsing, and strict VID:PID whitelists (`169 / 169` self-tests).

## v1.0.4 (2026-12-04)
- Added **Ring style** (`圆环`) for the taskbar battery strip alongside the classic **Name** (`名称`) style: renders a compact 20 DIP pure-vector progress ring around per-category device icons (mouse, headset, keyboard, controller, speaker, generic) with bold percentage readouts, plus a lightweight charging bolt indicator across both styles.
- Upgraded the taskbar backdrop toggle into a 3-way **Background selector** (`高对比` High Contrast / `跟随主题` Follow Theme / `透明` Transparent), seamlessly migrating legacy `TaskbarHighContrast` settings. Transparent mode blends directly into the Windows taskbar and automatically adapts icons, dividers, and bright status colors for light taskbars via cached, event-driven `SystemUsesLightTheme` detection.
- Preserved lightweight single-file footprint (~435 KB EXE) and ~2.5 MB tray memory discipline using frozen brushes and `StreamGeometry` with zero extra timers or bitmap caches.
- Added 9 unit tests covering ring arc geometry edge cases (`0% / 30% / 80% / 100%`), light-surface color contrast adaptation, and legacy background setting migration (`151 / 151` self-tests).

## v1.0.3 (2026-12-02)
- Added per-device **Taskbar visibility toggle** (`任务栏` / `已隐藏`) with pure-vector icons directly on each online dashboard device card (shown only when the taskbar strip is enabled, persisted under `HKCU\Software\DeskVolt\TaskbarHidden`). Users with multiple mice, headsets, or keyboards can now freely choose which devices appear on the taskbar.
- Improved **online device counting & focus priority**: `台在线` now counts only live responsive devices (displaying sleeping/unresponsive receivers separately as `待机`), and `DevicePriority` prioritizes live devices over stale cached readings so standby headsets never steal focus from active mice.
- Polished dashboard card layout (`204px` height, comfortable meter padding) to prevent sub-line text clipping on cached readings, and removed default WPF dashed focus rings on scroll containers.
- Added 8 unit tests covering per-device taskbar visibility filtering and live-vs-standby priority (`142 / 142` self-tests).

## v1.0.2 (2026-11-27)
- Added a **Taskbar Position** setting (`Auto` / `Left` / `Right`) with animated segmented control and registry persistence (`TaskbarPosition`). Windows 11 centered taskbar users can now choose bottom-right docking next to the system tray (avoiding left-side widgets), while left-aligned and Windows 10 taskbars safely fall back to bottom-right without covering the Start button.
- Replaced hardcoded single-device taskbar name aliasing with a **generic English shortener** for long peripheral names (strips trailing `2.4`/`Wireless`/`RGB` and common brand prefixes only when exceeding taskbar chip width, e.g., `Razer BlackShark V2 Pro 2.4` → `BlackShark V2 Pro`).
- Added 10 unit tests covering taskbar position preferences, overflow fallbacks, and generic name shortening (`134 / 134` self-tests).

## v1.0.1 (2026-11-27)
- Added automatic **Windows 10 & Windows 11 left-aligned taskbar** support for the taskbar battery strip (docks cleanly on the bottom-right next to the system tray while avoiding right-side widgets/weather and vertical taskbars; Windows 11 centered taskbars continue docking bottom-left with automatic right-side fallback).
- Added 6 unit tests covering Windows 11 centered, overflow fallback, Windows 10 horizontal, Windows 11 left-aligned, vertical, and narrow taskbar placement (`124 / 124` self-tests).

## v1.0.0 (2026-11-26)
- Initial open-source release of **DeskVolt**.
- Modular single-file WPF + pure Win32 architecture (~350 KB EXE, ~2.5 MB tray memory footprint, zero external dependencies, zero network access).
- Universal battery discovery: Windows Bluetooth properties, BLE GATT (`0x180F`/`0x2A19`) fallback, standard HID (`0x06/0x20` & `0x85` Battery System), and Windows XInput wireless controllers.
- Dedicated 2.4G protocols for Logitech, Razer, ASUS ROG, SteelSeries, Corsair, HyperX, ATK/VXE/VGN/Dareu/Pulsar (with automatic CID/MID model identification), MCHOSE, and Lamzu.
- Self-learning local remaining usage estimator (EWMA), charge session tracking, custom device renaming, searchable device inventory, tray hover/menu windows, and icon-aligned Windows 11 centered taskbar strip.
- Windows 11 Fluent UI with WinUI 3 motion curves, pure vector icons, 4 accent themes (Blue / Amber / Mint / Sakura) × System/Light/Dark, and synchronized DWM titlebar styling.
