# Changelog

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
