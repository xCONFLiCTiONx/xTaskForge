# xTaskForge

**xTaskForge is a lightweight Windows 11 system tray utility that keeps your PC awake while audio plays, gives you one-click display and HDR toggles, and lets you build a custom tray menu for your own scripts and executables.**

Instead of running half a dozen separate tray utilities for sleep prevention, resolution switching, and script shortcuts, xTaskForge unifies event-driven WASAPI audio detection, configurable automation tasks, and secure local IPC into a single dark-themed .NET 8 WPF app.

---

## Why xTaskForge?

- **Windows sleeps right in the middle of podcasts, music, or background renders** — forcing you to wiggle the mouse or disable power management permanently.
- **Switching between 4K, 1080p, and HDR takes too many clicks** — burying routine display toggles deep inside Windows Settings.
- **Everyday PowerShell and batch scripts are scattered across folders** — making them tedious to launch, edit, or trigger from the system tray.
- **xTaskForge puts smart power, display, and script control in one tray icon** — reacting automatically to audio with zero polling overhead while keeping custom automations one click away.

---

## Key Features

- **Audio-Aware Sleep Prevention & Live Tray Icon** — Uses event-driven WASAPI audio detection (zero polling) with multi-reason reference-counted sleep prevention to keep Windows awake while audio plays or tasks run, updating the tray icon automatically (`icon1.ico` playing, `icon.ico` idle) and restoring normal sleep when finished.
- **Dynamic Tray Menu Customization** — Add, edit, reorder (Move Up/Down), test-run, and remove tray menu entries and double-click actions directly from the dark-themed UI.
- **Built-In Display & HDR Controls** — Trigger native shortcuts and display profiles for `3840×2160`, `1920×1080`, and HDR toggle (`Win+Alt+B`) right from the tray.
- **Configurable Script & Executable Launcher** — Register `.ps1`, `.bat`, `.cmd`, or `.exe` tasks with custom launchers, arguments, and working directories, and open any script directly in Notepad to edit.
- **Secured Local Named Pipe IPC & Chrome Native Messaging** — Automate tray icons, menu items, audio state, and tasks from external tools over `\\.\pipe\xTaskForgePipe` (protected by Windows User SID ACLs, with no HTTP listener) or Chrome extensions via `com.xtaskforge.helper` (`xTaskForge.exe --native-messaging`).
- **One-Click Windows Startup Integration** — Toggle "Start with Windows" directly inside the app to manage `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` automatically.

---

## How It Works

1. **Launch & Minimize to Tray** — Start xTaskForge (or enable Start with Windows) and let it run quietly in your Windows 11 notification area.
2. **Automatic Audio Guard** — WASAPI notifies xTaskForge the instant audio starts or stops, holding Windows awake only while needed and swapping the tray icon to reflect live state.
3. **Customize Your Tray Menu & Tasks** — Add PowerShell, batch, or executable tasks in the main window, bind display/HDR shortcuts, and arrange menu order to match your workflow.
4. **Trigger Locally or via IPC** — Run actions from the tray menu, double-click the tray icon, or invoke commands securely through the local Named Pipe or Chrome Native Messaging host.

---

## Privacy & Security

- **Zero Network Listeners** — Local automation uses a Windows Named Pipe (`\\.\pipe\xTaskForgePipe`) restricted by Windows User SID ACLs instead of opening an HTTP port.
- **100% Offline & Zero Telemetry** — No cloud accounts, background phone-home calls, or usage analytics.
- **Local Transparent Config Files** — All scripts, task definitions, and tray menu layouts live as plain JSON and script files under `%LOCALAPPDATA%\xTaskForge\`.
- **Open Source (GPL-3.0)** — Auditable C# / WPF source code with explicit control over every script you choose to run.

---

## How It Compares

| Capability | Typical Tray / Keep-Awake Tools | xTaskForge |
|---|---|---|
| **Sleep Prevention** | Static "always awake" timer or polling loop | Event-driven WASAPI audio + reference-counted tasks |
| **Display & Script Actions** | Separate apps for display toggles & launchers | Unified 4K/1080p/HDR shortcuts + `.ps1`/`.bat`/`.exe` tasks |
| **Tray Menu Editing** | Hardcoded menus or manual config edits | Visual drag/reorder UI + live JSON config |
| **External Automation** | Insecure local HTTP server or none | SID-ACL Windows Named Pipe + Chrome Native Messaging |

---

## Configuration Locations

- **Scripts**: `%LOCALAPPDATA%\xTaskForge\scripts\`
- **Task definitions and app preferences**: `%LOCALAPPDATA%\xTaskForge\settings.json`
- **Tray menu and double-click preferences**: `%LOCALAPPDATA%\xTaskForge\tray_menu.json`

You can edit everything directly in the app UI, or click **Edit settings.json** / **Edit tray_menu.json** to modify the JSON files directly.

## Build

A GitHub Actions workflow builds the Windows WPF project on pushes and pull requests. You can also build locally on Windows with the .NET 8 SDK:

```powershell
# Using the build script (Release default)
.\.build.ps1

# Or directly with the .NET CLI
dotnet restore
dotnet build -c Release
dotnet run --project src\xTaskForge.csproj
```

## License

Licensed under the **GNU General Public License v3.0 (GPL-3.0)**. See [LICENSE](LICENSE) for details.
