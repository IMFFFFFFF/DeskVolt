# Changelog

## v1.0.1 (2026-11-27)
- Added automatic **Windows 10 & Windows 11 left-aligned taskbar** support for the taskbar battery strip (docks cleanly on the bottom-right next to the system tray while avoiding right-side widgets/weather and vertical taskbars; Windows 11 centered taskbars continue docking bottom-left with automatic right-side fallback).
- Added 6 unit tests covering Windows 11 centered, overflow fallback, Windows 10 horizontal, Windows 11 left-aligned, vertical, and narrow taskbar placement (`124 / 124` self-tests).

## v1.0.0 (2026-11-26)
- Initial open-source release of **DeskVolt**.
- Modular single-file WPF + pure Win32 architecture (~350 KB EXE, ~2.5 MB tray memory footprint, zero external dependencies, zero network access).
- Universal battery discovery: Windows Bluetooth properties, BLE GATT (`0x180F`/`0x2A19`) fallback, standard HID (`0x06/0x20` & `0x85` Battery System), and Windows XInput wireless controllers.
- Dedicated 2.4G protocols for Logitech, Razer, ASUS ROG, SteelSeries, Corsair, HyperX, ATK/VXE/VGN/Dareu/Pulsar (with automatic CID/MID model identification), MCHOSE, and Lamzu.
- Self-learning local remaining usage estimator (EWMA), charge session tracking, custom device renaming, searchable device inventory, tray hover/menu windows, and icon-aligned Windows 11 centered taskbar strip.
- FlClash × Windows 11 Fluent UI with WinUI 3 motion curves, pure vector icons, 4 accent themes (Blue / Amber / Mint / Sakura) × System/Light/Dark, and synchronized DWM titlebar styling.
