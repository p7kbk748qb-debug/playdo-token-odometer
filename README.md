# PlayDo’s Token Odometer

### An extremely customizable AI token odometer for Windows and macOS

Track the AI tools you use. Open the full dashboard, keep a Tiny counter in the corner or show just the number on the Windows taskbar.

**Free and open source. Local records. No account keys or background AI calls.**

## Download and install

**[Get the latest release](https://github.com/p7kbk748qb-debug/playdo-token-odometer/releases/latest)** or download **v0.10.0 · Taskbar fix, Display page and setup guide** below.

| Platform | Download | Install |
| --- | --- | --- |
| Windows x64 | [Download Windows Setup](https://github.com/p7kbk748qb-debug/playdo-token-odometer/releases/latest/download/PlayDo-Token-Odometer-Setup-win-x64.exe) | Run Setup, then launch **PlayDo's Token Odometer** from Start. |
| macOS 15+ · Apple Silicon | [Download Apple Silicon DMG (v0.9.0)](https://github.com/p7kbk748qb-debug/playdo-token-odometer/releases/download/v0.9.0/PlayDo-Token-Odometer-0.9.0-osx-arm64.dmg) | Open the DMG and drag the app to Applications. |
| macOS 15+ · Intel | [Download Intel Mac DMG](https://github.com/p7kbk748qb-debug/playdo-token-odometer/releases/download/v0.10.0/PlayDo-Token-Odometer-0.10.0-osx-x64.dmg) | Open the DMG and drag the app to Applications. |

[Release notes and SHA256 checksums](https://github.com/p7kbk748qb-debug/playdo-token-odometer/releases/tag/v0.10.0) · [Project website](https://p7kbk748qb-debug.github.io/playdo-token-odometer/) · [MIT license](LICENSE)

**On Windows**, open **Display**, select **Taskbar** and press **Use Taskbar**. Click the number beside the system tray to reopen the dashboard, or right-click it for periods and options. Closing the dashboard keeps the number visible. In **Display**, turn on the Codex or Claude Code bars to see how much of each plan you have left.

![The redesigned dashboard with sample usage, a seven-day chart and Codex allowance](https://raw.githubusercontent.com/p7kbk748qb-debug/playdo-token-odometer/main/assets/screenshots/desktop-overview.png)

Screenshots use synthetic reports. They do not contain the owner’s usage history.

## See your plan limits

**Overview** shows the 5-hour and weekly windows reported by each selected provider. The percentages come from the provider. They are independent of the token period. Reset times use your local clock. Reports older than 15 minutes are flagged, and expired windows wait for a new reading.

Codex limits come from local session reports. For Claude Code, review the optional status line connection in **Providers**. It can capture the [rate limits Claude Code provides](https://code.claude.com/docs/en/statusline) after an eligible response. A missing reading says why, such as Not connected or No 5h limit. Token counting works independently of this connection.

## Make it yours

- **Ten coordinated presets:** Graphite, Instrument, Arctic, Terminal, Winter, Hazy, Aurora, Blueprint, Sunset and Paper.
- **Saved looks.** Open Appearance, choose a preset, then set the interface font, number font, number ink and face detail. Give the combination a name and choose **Save look**. Select a saved look and choose **Apply** to bring it back.
- **Counter faces.** Use the preset’s finish or choose Plain, Scale, Grid, Rules or Dots on the dashboard. Number ink also carries into Compact, Mini and Tiny.
- **Font variety:** choose installed serif, sans, monospace and display families. Every name previews its own typeface, including the selected font. Interface and number fonts are independent.
- **Desktop layouts.** Choose Dashboard, Compact, Mini or the 300 × 68 DIP Tiny counter.
- **[Taskbar mode](portable/WINDOWS-INSTALL.md#taskbar-mode) for Windows.** Show the exact total for your selected period and tools beside the system tray. The counter uses a transparent overlay and hides when space is tight.
- **Desktop controls:** Solid, tinted Glass or fully Clear backgrounds, always-on-top, corner placement, and drag-to-move widgets. Change backgrounds in Display or the widget’s right-click menu.
- **Independent Mini/Compact contents:** allowance bars, reset times, input/output, top model and activity status.
- **Motion you control:** optional count-up animation with a Reduce motion override. Hidden windows stop UI refresh and animation.
- **Your providers, your total:** enable the programs you want; disable the rest. Today, 7 days, Recorded, model breakdown and CSV use that selection.

![Ten preset palettes with their own typography, and separate live font selectors](https://raw.githubusercontent.com/p7kbk748qb-debug/playdo-token-odometer/main/assets/screenshots/desktop-appearance.png)

## Supported programs

| Program | Source | Coverage |
| --- | --- | --- |
| Codex | Local session JSONL | Input, cached input, output and reported account allowance |
| Claude Code | Local assistant usage JSONL | Input, cache reads/writes and output, including subagents. Optional status line reports for plan limits |
| Gemini CLI | Local session JSON / JSONL | Reported token totals including thought tokens |
| OpenCode | Read-only local SQLite | Assistant input, output, reasoning and cache tokens |

Detected sources appear on **Providers**. Select any combination, or choose a custom source folder. Disabled providers stop collection. Missing or unsupported reports are labeled; they do not stand in for verified zero usage.

These are observed local formats, not account integrations. Web-only ChatGPT or Claude conversations and tools without local token reports are not supported. Token counts do not convert directly into subscription credits. [Provider and portability audit](https://github.com/p7kbk748qb-debug/playdo-token-odometer/blob/main/docs/PORTABILITY-AUDIT.md).

## Install

**Windows:** open the downloaded Setup executable and follow the prompts. Setup installs for your Windows account, includes the runtime, and adds the app to Start. The release also includes a portable ZIP. [Windows installation and history import](https://github.com/p7kbk748qb-debug/playdo-token-odometer/blob/main/portable/WINDOWS-INSTALL.md).

**macOS 15+:** choose the package for your processor, mount the DMG, and drag the app into Applications. The runtime is included. [Mac installation guide](https://github.com/p7kbk748qb-debug/playdo-token-odometer/blob/main/portable/MACOS-INSTALL.md).

Windows builds are unsigned. macOS bundles are ad-hoc signed and **not Apple notarized**. Review the release/source before deciding to allow a first launch. Use the per-app OS approval flow; do not disable system protections globally.

Version 0.6 introduces the native UI shared across Windows and macOS. Existing Windows users should keep the previous app folder and import history **before the first launch** of the new version. Import copies consistent SQLite snapshots and keeps the original caches. Existing target data is never replaced. [Legacy Windows v0.5.0](https://github.com/p7kbk748qb-debug/playdo-token-odometer/releases/tag/v0.5.0) remains available.

## What the counter means

Total is input plus output. Cached input is already included in input; reasoning is included in output. Claude Code and OpenCode separate cache reads/writes, which the adapters normalize into input. Gemini’s reported total includes thought tokens. Repeat responses and replayed local records are deduplicated.

Today follows the computer’s local calendar. The 7-day period includes today. Recorded covers imported, readable local reports. Missing logs, other devices, compressed archives and format changes can limit coverage. The app displays each provider’s plan limits as a separate, dated snapshot.

## Local data and controls

- Windows data: `%LOCALAPPDATA%/PlayDo/TokenOdometer/Desktop`
- Mac data: `~/Library/Application Support/PlayDo Token Odometer`
- Close the window to keep tracking in the tray/menu bar. Use Exit to stop it.
- Use Display to choose and configure a view, and Settings to pause collection.
- CSV exports aggregate provider/model counts, without session IDs, working folders or conversation text.
- The application does not upload usage or read account credentials.

CLI overrides: `--data`, `--codex-home`, `--claude-home`, `--gemini-home`, `--opencode-home`, and `--import-legacy`. Provider folders can also be changed in the UI.

## Build and contribute

The shared C# ledger and Windows legacy source are in `src/`. The portable UI, provider adapters and packaging are in `portable/`. Build with .NET SDK 10:

```powershell
dotnet run --project portable/Tests/Odometer.Tests.csproj
dotnet run --project portable/ProviderTests/ProviderTests.csproj
dotnet run --project portable/Desktop/PlayDo.Odometer.Desktop.csproj
./portable/package.ps1 -Runtime win-x64
```

On macOS, use `osx-arm64` or `osx-x64`. CI tests native packages on all three targets, including DMG mounting and app launch. Test fixtures and screenshots are synthetic.

If it helps your workflow, a GitHub star helps others find it. [Report a bug](https://github.com/p7kbk748qb-debug/playdo-token-odometer/issues) or contribute a documented provider adapter with synthetic tests. Please keep real logs, databases, account keys and private file paths out of public reports.

An independent community project. Product names belong to their respective owners.
