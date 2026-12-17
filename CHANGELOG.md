# Changelog

## v1.0.10 (2026-12-18)
- **Added Inphic & OnMicro 2.4G wireless mouse protocols** (`InphicProtocol.cs`, `ProtocolBase.cs`, `Models.cs`):
  - **OM6239 (`32C2:0027`)** (`InphicOm6239Protocol`): supports **Inphic A9 Explorer V2 (英菲克 A9 探索版 V2)**, **INX SE**, **M1 V2**, **X9 Pro**, and sibling OM6239 mice over `0xFF0F/0x0001` (`IN 32 / OUT 16`, `Report ID 0x0E`). Sends read-only `0x0E 0x20` for battery percentage (`0..100`), charging state, and online/sleep detection (avoiding stale sleeping readings), plus `0x0E 0x2D` for 32-bit mouse `FWID` identification (`0x00710100` → `Inphic INX SE`, unknown FWIDs displayed in diagnostic notes for future naming).
  - **Inphic IN10 (`1D57:FA65`)** (`InphicIn10Protocol`): pure read-only passive listener on `IF2 0x000A/0x0000` for 5-byte `0x03` battery broadcasts (zero writes).
  - **HS6209 (`0xFFB5/0x0001`, 8-byte `0xB5`)** (`Hs6209MouseProtocol`): strictly whitelisted support for `1EA7:0064/0066/0169` (Inphic M1 / HS6209), `32C2:0018/0064/0066` (Inphic F1S / Acer PopGo / HS6209), `145F:0326` (Trust GXT 929 HELOX), and `2B89:0043` (UGREEN wireless mouse), with interrupt `Write` + native `SetOutputReport` fallback and `B5 67` / `B5 05 94` sleep-link detection.
- Expanded self-test suite from `251` to **`256 / 256`** passing assertions (`SelfTest.cs`) and updated `THIRD_PARTY_NOTICES.md` with MIT protocol references.

## v1.0.9 (2026-12-11)
- **Fixed Rapoo VT Gen-2 battery readout without vendor software running** (`RapooProtocol.cs`, `NativeMethods.cs`):
  - Added `HidHandle.OpenWriteOnly` (`GENERIC_WRITE`) fallback so Windows output-only HID control collections (`IN 0 · OUT 33`) open reliably when `GENERIC_READ | GENERIC_WRITE` is rejected.
  - Hardened `0xFF00` control (`0x000E` / `OUT 33`) and feature-response (`0x000F` / `F 33`) endpoint matching (strictly excluding `0x0010` and never blind-writing to `OUT 19` or touching Feature `0x2B`).
  - Upgraded VT Gen-2 (`VT_nrf54L` / `LM20RT`, e.g. **VT9 MAX MASTER V2** `24AE:1473`) active trigger to a two-stage read-only handshake supporting both wireless (`0xA5`) and wired (`0xFF`) modes: firmware-version query (`06 <conn> A3 00`) + `Feature 0x08` drain, followed by read-only polling-rate EEPROM query (`06 <conn> A4 01 80 08 00`) + `Feature 0x08` drain to prompt an immediate `Report 0x07` status push.
  - Updated `ParseVtStatusReport` to accept official Rapoo `batStatus == 0x03` (full / on-charger) alongside `0x01` and `0x02`.
- **Fixed Logitech receiver device-type misclassification & hardened HID++ 2.0** (`LogitechProtocol.cs`, `Models.cs`, `Scanner.cs`):
  - Added native HID++ 2.0 `0x0005` `fn 0x02` (`getDeviceType`) querying so keyboards/headsets/controllers paired to multi-collection receivers (such as **G915 X LS** on `046D:C541`) accurately report their real device category on both dashboard cards and the inventory table instead of defaulting to Mouse.
  - Added rotating high `SoftwareId` values (`0x0A, 0x0B, 0x0C, 0x0E, 0x0F`, avoiding `0x01` and `0x0D` used by G HUB) to prevent cross-talk on shared Windows HID collections, plus immediate `0xFF` / `0x8F` error short-circuiting and proper HID++ 2.0-before-1.0 query ordering.
  - Hardened `0x1004` (`UnifiedBattery`) with discrete level-mask fallback and all-zero rejection, `0x1000` (`BatteryStatus`) with full-status handling, and `0x1001` (`BatteryVoltage`) with a `2500..5000 mV` validity range (blocking `0xFFFF`/`0x0000` filler values from clamping to `100%`) and `VoltageMv` telemetry.
  - Added common Logitech keyboard model fallbacks (`G915 / G715 / G515 / MX Keys / MX Mechanical` etc.) in `L10n.KindFromName`, and appended matched protocol & note lines to per-interface diagnostic copies.
- Expanded self-test suite from `243` to **`251 / 251`** passing assertions (`SelfTest.cs`).

## v1.0.8 (2026-12-10)
- **Major multi-brand wireless peripheral expansion** (~250+ additional verified PIDs via lazy-loaded, single-source per-brand catalogs while keeping the single-file binary at ~553 KB):
  - **Rapoo (`0x24AE`)** (`RapooProtocol.cs`): added 5 verified Rapoo protocol families (~95 models / ~180 PIDs) — `Report 0x07` (`VT_nrf54L` / `LM20RT` full VT0–VT9S, VT2 RT, ESM6xx series, including exact `24AE:1473` **Rapoo VT9 MAX MASTER V2**), `Report 0x08` (`VT1 SE` / `VT7 SE`), `Report 0xBB 0xB0` (`MT550`–`MT770L` / `MT760PRO` / `VT9 Pro`), `Report 0xBC` (`M510`), and `Report 0xBD 0x01` (`V700diy-75/87/98` & `A83 Air`), plus a strict read-only `FF00/0002 IN 19` fallback for future VT Gen-2 PIDs. Never touches Feature Report `0x2B`.
  - **Corsair (`0x1B1C`)** (`CorsairProtocol.cs`, 19 PIDs): fixed Slipstream routed mouse/keyboard request framing (removed stray `0x02` byte, symmetric 64B/65B fallback, locked strictly to `FF42:0001` command channel); added lightweight non-popping heartbeat and support for **HS80 Max**, **Void v2**, **Virtuoso Max**, **Void Elite** (`0A55` `FFC5:0001`), **M65 RGB Ultra Wireless** (`1BA6/1BB5` with charge state), **K65 PLUS Wireless** (`2B07`), **SABRE v3 PRO** (`2B42/2B43` Slipstream V2), and **K63 Wireless** (`1B50` NXP `0E 50`).
  - **SteelSeries (`0x1038`)** (`SteelSeriesProtocol.cs`, 46 PIDs): added **Arctis Nova 5 / 5X**, **Nova 3P / 3X**, **Nova 7P (`2298`)**, **Arctis GameBuds / X**, **Arctis Nova Elite (`2244`)**, **Rival 3 Wireless Gen 2 (`1872`)**, and classic **Arctis 1 / 1X / 7X / 7P / Pro 2019 / 9 / Pro Wireless**; improved Rival 3 non-echo reply parsing with all-zero/noise rejection and Arctis 7 (2019) `06 14` link check + 64B zero-padding compatibility.
  - **HyperX (`0x03F0` / `0x0951`)** (extracted to `HyperXProtocol.cs`, 23 VID:PID entries / 9 sub-protocols): fixed misclassified `0951:1718` to **Cloud II Wireless (Kingston)** (`FF13:0001` 62B preamble); fixed Cloud III `0x66` command-echo handling and unready zero-state filtering; added **Cloud II Wireless (HP)**, **Cloud III** alternate receivers (`0FCC`/`0C9D`), **Cloud II Core**, **Cloud III S**, **Cloud Alpha 2**, **Cloud Core Wireless**, and **Pulsefire Haste 2 Wireless** (`0D97`/`0F98`), plus Cloud Alpha connection/charging queries.
  - **MCHOSE / VGN / AULA / ATK** (`GamingProtocols.cs`, `NordicProtocols.cs`, `ProtocolBase.cs`):
    - Upgraded `MchoseProtocol` to prefer read-only inverted RealTek Feature `0x11 0x06` (`5253:*`, whitelisted `3837` mice, `41E4:1101/1102` A5 V2 Ultra, `0BDA:4762` G3 Ultra) and added **K7 V2 Ultra+** (`3837:1018` V2 `0x4D 0x0900`), **A5 Pro Max Gen-1** (`2023:F013/F015/F019`), and **MCHOSE G7** (`A8A5:2255`).
    - Added `MchoseHeadsetProtocol` for **V9 Turbo+** (`3837:6008/600A`), **MCHOSE X9** (`3837:6045`, never touching wired `6044`), and **V9 Pro** (`291D:385D`), and ordered `MchoseKeyboardProtocol` before `MchoseProtocol`.
    - Added **VGN Beiying** `13 4A 01` keyboards (`391D:2A01/2A02`, `258A:027B/024F/027F`), **AULA F87 Pro V2C** (`0C45:FEFC` `FF80:0001` `00 AA 10`), **ATK X1 Ultimate NearLink** (`373B:108C/108B`), and name-gated **ATK V75X / VGN N75 PRO** (`320F:5088/5055`).
    - Removed unsupported `362D:D101` candidate from `Sonix2001KeyboardProtocol` and `KnownDevices` (confirmed non-responsive to `20 01` in Issue #1).
- Expanded self-test suite from `209` to **`243 / 243`** passing assertions covering all new protocol parsers, frame builders, catalog lookups, whitelist boundaries, and edge-case regressions (`SelfTest.cs`).
- Updated `THIRD_PARTY_NOTICES.md` with additional MIT-licensed community protocol references.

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
