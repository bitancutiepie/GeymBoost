<p align="center">
  <img src="assets/banner.svg" alt="GameBoost: one-click PC boost before gaming, with a clean restore when you finish" width="100%">
</p>

<p align="center">
  <b>Get smoother games in one click, then switch your PC right back to normal when you're done.</b>
</p>

> **Note — Personal Machine Build:** This app is tuned specifically for my own Windows 11 laptop (11th Gen Intel i5-1155G7, Intel Iris Xe 100 Hz, Intel Wi-Fi 6 AX201, and Huawei PC Manager services). If you want to use it on your own PC, check [Adapting it for your own PC](#adapting-it-for-your-own-pc) below.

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

### Option 1: Open the app

Build the app and launch it:

```powershell
dotnet build src/GameBoost/GameBoost.csproj -c Release --nologo
Start-Process ".\src\GameBoost\bin\Release\net8.0-windows\GameBoost.exe"
```

### Option 2: Try it safely first (Dry-Run)

Want to test the buttons and app list without changing any real PC settings? Run with `--dry-run`:

```powershell
Start-Process ".\src\GameBoost\bin\Release\net8.0-windows\GameBoost.exe" -ArgumentList "--dry-run"
```

### Run tests

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 11:

```powershell
dotnet test --nologo
```

## Adapting it for your own PC

Because the default lists match my laptop's installed apps and Huawei background services, you should tweak one file before building for your own machine:

1. Open [AppConfig.cs](src/GameBoost/Core/Models/AppConfig.cs) and adjust:
   - `HeavyAppsToClose` — apps you want closed before gaming (browsers, editors, etc.)
   - `UtilityAppsToPauseAndRelaunch` — tray apps to close while gaming and reopen afterward
   - `TargetServices` — background Windows or laptop-brand services to pause while gaming
   - `ProtectedProcesses` / `HardProtectedServices` — games, voice chat, and brand-specific fan/audio services you never want touched
2. Rebuild and test with `--dry-run` first to make sure everything behaves the way you expect.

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
