<p align="center">
  <img src="assets/banner.svg" alt="GameBoost: one-click PC boost before gaming, with a clean restore when you finish" width="100%">
</p>

<p align="center">
  <b>Get smoother games in one click, then switch your PC right back to normal when you're done.</b>
</p>

> **Adaptive Setup Included:** Download `GameBoost-Setup.exe` from [Releases](https://github.com/bitancutiepie/GeymBoost/releases) — it scans your PC's CPU, graphics card, memory, Wi-Fi/Ethernet, and laptop brand during install and adapts automatically! *(Originally built and tested on a Windows 11 Huawei Intel i5-1155G7 / Iris Xe laptop.)*

<p align="center">
  <a href="#quick-start">Quick start</a> ·
  <a href="#features">Features</a> ·
  <a href="#how-it-works">How it works</a> ·
  <a href="#safety">Safety</a>
</p>

<img src="assets/divider.svg" alt="" width="100%">

## Why GameBoost?

Background browsers, updaters, and stray apps eat up memory and cause random lag spikes while you play. **GameBoost** clears out that clutter when you're ready to game, remembers your exact setup, and puts everything back when you turn it off.

## Features

<p align="center">
  <img src="assets/feature-smooth.svg" width="32%" alt="Smoother games">
  <img src="assets/feature-safe.svg" width="32%" alt="Safe and reversible">
  <img src="assets/feature-live.svg" width="32%" alt="Live and simple">
</p>

- **Full-performance mode:** Turns on Windows' best performance power setting and boosts game priority while you play.
- **Smart app cleanup:** Shows open apps in real time with their memory usage. Uncheck anything you want to keep, or click **×** to close one right away.
- **Anti-lag Wi-Fi & memory cleanup:** Stops background Wi-Fi scanning (a common cause of sudden ping spikes) and clears unused cached memory.
- **Quiet focus:** Mutes distracting desktop pop-ups until you finish gaming.
- **Auto-restore after a crash:** If your PC restarts unexpectedly mid-game, GameBoost automatically restores your settings the next time you sign in.

## How it works

<p align="center">
  <img src="assets/architecture.svg" alt="Four-step flow: Open, Turn ON, Play, Turn OFF" width="95%">
</p>

1. **Before gaming:** Open **GameBoost** from your Start Menu or Taskbar, uncheck any app you want to keep open, and click **Turn Game Mode ON**.
2. **While gaming:** Click **Minimize to Tray**—it uses almost zero memory or CPU while you play.
3. **After gaming:** Right-click the cat icon in your system tray and click **Turn Game Mode OFF & Restore**.

## Quick start

### Option 1: One-click Setup Installer (Recommended)

1. Download **`GameBoost-Setup.exe`** from the [latest GitHub Release](https://github.com/bitancutiepie/GeymBoost/releases/latest).
2. Run it — the Setup Wizard scans your PC specs, picks safe defaults for your hardware, and lets you review everything before installing.
3. Launch **GameBoost** from your Start Menu or Desktop shortcut (can also be uninstalled cleanly from Windows **Settings → Apps**).

### Option 2: Build from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 11:

```powershell
dotnet test --nologo
.\build-installer.ps1
```

Or run the app directly in safe preview mode (`--dry-run`) without changing any real PC settings:

```powershell
dotnet build src/GameBoost/GameBoost.csproj -c Release --nologo
Start-Process ".\src\GameBoost\bin\Release\net8.0-windows\GameBoost.exe" -ArgumentList "--dry-run"
```

## Adapting it for your own PC

The Setup Wizard handles hardware, power mode, Wi-Fi vs. Ethernet, and brand detection automatically. If you also want to customize which apps or background services are targeted by default:

1. Open [AppConfig.cs](src/GameBoost/Core/Models/AppConfig.cs) (or click **Whitelist** inside the app) and adjust:
   - `HeavyAppsToClose` — apps you want closed before gaming (browsers, editors, etc.)
   - `UtilityAppsToPauseAndRelaunch` — tray apps to close while gaming and reopen afterward
   - `TargetServices` — background Windows or brand services to pause while gaming
   - `ProtectedProcesses` / `HardProtectedServices` — games, voice chat, and fan/audio services you never want touched
2. Run `.\build-installer.ps1` to rebuild `dist\GameBoost-Setup.exe`.

## Safety

GameBoost is built to stay friendly with competitive multiplayer games and your laptop's built-in controls:

<details>
<summary><b>What GameBoost protects automatically</b></summary>

| Category | Protected by default |
| :--- | :--- |
| **Voice & Launchers** | Discord, Steam, Riot Client, Epic Games, Battle.net |
| **Games & Anti-Cheat** | Valorant / Vanguard, CS2, Roblox, Fortnite, Apex, League of Legends, BattlEye, Easy Anti-Cheat |
| **Security & Audio** | Windows Defender, system audio, and Huawei fan/power controls |
| **Unsaved Work** | Asks open apps to close politely—never force-kills a window with an unsaved prompt |

</details>

You can also click the **Shield** icon next to any app in the list—or click **Whitelist**—to protect or unprotect apps anytime.
