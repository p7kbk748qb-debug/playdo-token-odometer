# Changelog

## Unreleased

- Windows Setup now removes the previous installed version’s program files when updating.
- The taskbar counter no longer takes focus from other apps when it returns after being minimized. Starting with Windows no longer brings a widget or the dashboard to the front.

## 0.10.0 — 2026-12-21

- Fixed the taskbar counter disappearing on a busy PC. The app could inherit a reduced priority from whatever launched it, which left it no time to return in front of the taskbar. It now restores normal priority at startup.
- A missing plan limit says why (Not connected, No report yet, No 5h limit, Resetting) instead of showing a dash.
- New **Display** page: choose where the counter appears and see only that view’s options, with a live reason whenever the taskbar counter is hidden. Claude plan limits moved to **Providers**.
- Added a short setup guide on Overview, a right-click menu on the taskbar counter, a visible status message bar and Ctrl+1 to Ctrl+5 page shortcuts.
- Claude setup accepts status line commands that use a runner’s full path, such as `"C:/Program Files/nodejs/node.exe" "status.js"`.
- Exiting while a large report is still being read no longer crashes.

## 0.9.0 — 2026-12-20

- Windows Taskbar mode now responds to changes in available space as apps open or close. The counter animates increases and respects Reduce motion.
- Add short, labeled Codex and Claude Code bars in Settings. Adjust the window, colors, size, order and motion. The default view shows the percentage remaining and prefers the five-hour window when available.
- Overview separates each provider’s reported plan limits from the token total. See the reset time, report age and unavailable readings.
- Claude Code allowance reporting is optional. Review the status line setup in Settings before connecting. Existing profiles keep their number-only layout until bars are enabled.

## 0.8.0 — 2026-12-12

- Added Taskbar mode on Windows. Select **Taskbar** in the layout menu or tray menu for a live, number-only counter beside the system tray. Click the number to open the dashboard. Closing it leaves the counter running.
- The transparent overlay uses free space on the primary horizontal taskbar. It hides when there is no room or the taskbar is unavailable. The tray icon and existing shortcut still open the app.
- Redesigned the Windows and macOS dashboard with toolbar navigation, a daily usage chart below the total, and a separate Codex allowance section. Appearance now opens with presets and a live counter preview.
- Existing preferences, saved looks, provider selections and usage history carry over. Taskbar mode is optional.

## 0.7.0 — 2026-11-27

- Added named looks to Appearance. Each look stores a base preset, two typefaces, number ink and a counter-face finish. Apply or remove looks from the same screen.
- Added five independent number colors with light and dark variants, plus Plain, Scale, Grid, Rules and Dots for the dashboard face. Each built-in preset has a default finish. The preview follows each edit.
- Redesigned the usage readout, provider contributions and widget settings, and updated the public screenshots with synthetic reports.
- Older preferences load with their existing settings. Choosing an appearance only changes the visual selections. Recording history, provider selection, widget layout and motion controls retain their own settings.

## 0.6.3 — 2026-11-15

- Added an optional Glass widget background: lightly tinted, translucent, rounded, with a subtle outline and opaque text.
- Added Solid / Glass / Clear choices in Settings and the widget’s right-click menu, including Tiny. The choice is saved across restarts.
- Kept existing Solid/Clear appearances for older settings, and retained the window-level transparency fix. Glass adds no animation timer or dependency.

## 0.6.2 — 2026-11-15

- Fixed the window-level Canvas binding repainting transparent widgets. Regression checks now include the full window layer in all three widget modes, plus restoration of the opaque dashboard.

- Fixed a throttled checkpoint incorrectly marking new usage clean before it reached disk. Pending progress now retries automatically after throttling or a failed save, without another usage event. Regression tests cover durable totals and warm restart.

- Made transparent widget mode background-free rather than 80% opaque, including its border and action-button fills. Widget tooltips identify the selected period and providers.

- Fixed square backing corners on Windows desktop widgets by matching the native window region to the rounded panel. Dashboard windows restore their normal shape.

## 0.6.1 — 2026-11-13

- Fixed a font-dropdown crash when Avalonia recycles an empty item. Added native open, scroll, select and reopen regression checks for both font pickers.
- Corrected bundled Inter font resolution, keeping installed font previews and all ten presets.
- Redesigned the dashboard with provider totals, an actual seven-day usage chart, separate allowance windows/reset times, cache share, report freshness and expandable model breakdowns.
- Refined navigation, typography, controls and narrow-window layout without removing providers, widget modes, transparency, exports or settings.
- Added optional 220 ms interface/chart effects. Reduce motion overrides them; hidden windows stop refresh and animation timers.

## 0.6.0 — 2026-11-12

- Added self-contained native desktop packages for Windows x64, Apple Silicon Macs and Intel Macs.
- Rebuilt the dashboard with separate Overview, Providers, Appearance and Settings pages.
- Added Gemini CLI session and OpenCode SQLite usage sources, independently selectable with Codex and Claude Code.
- Added a broader installed-font picker with names rendered in their own typeface, live number previews and ten coordinated presets.
- Preserved the four layouts, optional translucency, count-up animation, reduced motion, provider/model CSV and Mini/Compact widget choices.
- Added consistent, non-destructive legacy Windows cache import and local single-writer protection.
- macOS bundles are ad-hoc signed and not notarized. Windows packages are unsigned. The runtime is included.

## 0.5.0 — 2026-11-12

- Added Tiny: a 300 × 68 DIP number-only widget, draggable by its background or number, with small hide and dashboard controls.
- Tiny supports themes, transparency, corner placement, saved layout restoration and the existing right-click actions. Open it from the dashboard, tray, window picker, Ctrl+Shift+T or --tiny.
- Added optional **Animate token increases** in Appearance. A short native count-up runs only for increases in the same view, provider and scope. Reduce motion overrides it; hidden windows stop the timer.
- Included the transparent taskbar gauge icon, with nine native sizes.

## 0.4.0 — 2026-11-08

- Choose Codex, Claude Code, or both in the token counter, model breakdown and CSV export.
- Claude Code imports local assistant usage, including cache reads and writes, and deduplicates repeated responses across files and restarts.
- Mini and Compact have no separate title bar. Dock them to a screen corner or drag them freely, and optionally let the desktop show through the panel.
- Codex allowance remains a separate local snapshot. Claude Code plan allowance is not inferred from tokens.

## 0.3.1 — 2026-10-25

- Corrected the packaged README's widget guide and screenshot links so they also work outside a source checkout. Widget behavior is unchanged from 0.3.0.

## 0.3.0 — 2026-10-25

- Mini and Compact have separate saved widget settings, accessible from either window without expanding the dashboard.
- Show 5-hour and weekly Codex usage bars, optional reset times, input/output totals, the most-used model and activity status.
- Small windows fit the enabled widgets. Missing, older and expired allowance reports are labeled; hover for the report time.
- Existing themes, preferences, token history and taskbar identity are preserved. No new background requests or dependencies.

See [small window settings](https://github.com/p7kbk748qb-debug/playdo-token-odometer/blob/main/docs/SMALL-WINDOWS.md). Download the portable ZIP and checksum from [v0.3.0](https://github.com/p7kbk748qb-debug/playdo-token-odometer/releases/tag/v0.3.0).

## 0.2.0 — 2026-10-22

- Theme Studio with ten complete appearance presets, including Winter and Hazy, with coordinated typography and counter treatments.
- Dashboard, Compact and Mini layouts with saved appearance preferences.
- Separate interface and number fonts, restore-preset controls, copy total, aggregate CSV export and keyboard shortcuts.
- Approximate model usage rankings and retained local token accounting. Project tracking remains removed.
- Portable Windows x64 packaging with a strict public-file whitelist and SHA256 checksum.
- Version metadata, installation instructions, contribution guidance and MIT license.
- Public project documentation and issue templates for reproducible bug reports and feature proposals.

Download versioned assets and checksums from the [GitHub release page](https://github.com/p7kbk748qb-debug/playdo-token-odometer/releases/tag/v0.2.0).

## Earlier builds

- Native WPF token odometer, daily activity and recorded account allowance.
- Tray operation, single-instance restore, Start menu shortcuts and optional startup.
- Incremental local usage reads with replay protection and SQLite aggregate checkpoints.
