# PlayDo’s Token Odometer taskbar and usage implementation plan

> **For Astra Persistent** · Use Superpowers executing-plans to work through the checkboxes. The owner confirmed the behavior below on 2026-12-20. This handoff covers planning only. At implementation time, record each completed task and its evidence before moving on. Keep release and personal installation separate.

**Goal** — Keep the number stable on the Windows taskbar, animate new tokens and let users see real Codex and Claude Code allowance windows.

**Baseline** — [v0.8.0](https://github.com/p7kbk748qb-debug/playdo-token-odometer/releases/tag/v0.8.0), commit `0373074`. .NET 10, Avalonia 11.3.23, Windows overlay and cross-platform dashboard.

**Architecture** — Keep placement, animation and allowance data independent. The dashboard and taskbar should read the same per-provider snapshots. Only the dashboard needs full usage history and model breakdowns.

## Confirmed behavior

The existing transparent, number-only mode stays available. A click opens the dashboard. Closing it leaves the counter running. Existing users keep their chosen providers, period, appearance, animation preference and history. The token total always follows Today, 7 days or Recorded. Provider limits follow the actual account windows, independently of the token period.

- **Fix first** — The counter overlaps icons or flickers as apps open. Reproduce this with a busy taskbar before changing the overlay.
- **Layout** — Put two short labeled bars beside the number, one per enabled provider. Allow Codex only, Claude only, both or neither.
- **Window** — Start at five hours for each provider. Use weekly when it is the only reported window. Allow independent manual choices.
- **Meaning** — Show percentage **remaining**. A provider reporting 30% used gives a 70% filled bar. It drains as usage increases.
- **Motion** — Smooth increases with minimal lag. Choose the implementation for clarity and responsiveness.
- **Claude** — Guided opt-in setup in Settings must preserve any existing Claude Code status line.

### Recommended design details for Astra

Stack two compact rows to the right of the number to minimize width. Align the labels, tracks and percentages. A single enabled row is vertically centered. These examples use illustrative values.

```text
                  Codex  5h  ▰▰▰▰▰▰▰▱▱▱  70%
  27,409,543,245  Claude 7d  ▰▰▰▰▱▱▱▱▱▱  40%
```

Use smooth continuous tracks in the actual app. Start with a 44 DIP track, 3 DIP thickness, 11 DIP labels and tabular figures. Use cyan for Codex and warm amber for Claude, with contrast variants for light and dark taskbars. Keep the transparent surface free of a background box. The layout must adapt to the measured taskbar height. Hover or keyboard-accessible dashboard details show both available windows, exact percentage remaining, local reset time, countdown and last report age. For example, **Codex · 5h · 70% left · resets in 43 min**.

## Global constraints

- Keep the primary horizontal taskbar overlay transparent and free of window chrome. Leave Explorer, the Start menu, app buttons, notification area and full-screen apps usable.
- Preserve the existing local-only default. No stored account secrets, parsed browser sessions, usage-generating prompts or subscription limits inferred from token totals.
- No new always-running helper or per-frame polling. Stop motion when idle or hidden. Respect Reduce motion and keep the existing tray and pin recovery routes.
- Use synthetic fixtures and isolated data directories. Keep the user’s live database, pinned app and provider configuration untouched during development.

## Review focus

1. Explorer restarts or a display change invalidate old measurements while a scan is running.
2. A digit carry or duplicate report triggers resize jitter or a backwards animation.
3. A reset passes without a new report, or one provider lacks a weekly window.
4. Claude already has a custom status line, or its subscription exposes no eligible fields.
5. A narrow taskbar cannot fit all requested indicators or a user turns off a provider mid-session.

## 1. Stabilize the existing counter first

**Files** · `portable/Desktop/TaskbarCounter.cs`, `DesktopVerification.cs`, `MainWindow.axaml.cs`, `App.axaml.cs` in the same directory.

- [ ] With synthetic totals, open and close apps until the button row approaches the overlay. Repeat with pinned and unpinned apps and with tray icons appearing. Capture the overlap or flicker before editing. Record Windows version, alignment, scale and auto-hide. Capture only geometry, event times and hide reasons in opt-in diagnostics.
- [ ] Extend `VerifyTaskbarPlacement` with failing cases for changing tray bounds, obsolete async results, a crowded bar, Explorer replacement, sleep/resume and 100%, 125%, 150% and 200% scaling.
- [ ] Investigate the one-second refresh, 3–30 second button cache, single-point occlusion check and initial Show repositioning. Treat these as hypotheses. Invalidate the cached occupied edge on task-list changes, even if the legacy host rectangle is unchanged. Batch rapid events into one pending capture. Allow one background scan at a time. Discard obsolete results by generation and request the newest pending scan immediately. Keep a slow recovery check. Never block rendering on Explorer.
- [ ] Reserve a stable right edge and a safety gap from the occupied area. Treat a confirmed collision differently from a transient failed measurement. If space becomes unsafe, collapse or hide immediately. Restore a wider layout only after stable clearance, with extra padding before re-expanding. Do not call Hide/Show or SetWindowPos for unchanged valid placement. Confirm the overlay never intercepts tray icons.
- [ ] Verify 20 dashboard open/close cycles and 20 app open/close transitions. Check full-screen, auto-hide, a second monitor and Explorer recovery on a test PC. Pass when there is no icon overlap, visible flash during ordinary app launches, stranded window, or focus theft. Record cases that require real hardware. Commit the fix separately.

## 2. Restore motion without moving the window

**Files** · `portable/Desktop/TaskbarCounter.cs`, `MainWindow.axaml.cs`, `DesktopVerification.cs`. Reuse the existing dashboard easing and extract shared interpolation into `CounterMotion.cs` if needed.

- [ ] Pin the current failure with a synthetic 999 → 1,000 → 1,120 burst. Test unchanged values, a scope change, a decrease, a hidden overlay and a total larger than 32 bits.
- [ ] Replace the taskbar’s direct text swap for positive increments. Use a 240 ms cubic ease-out count-up by default, with tabular digits and no bounce or glow. Retarget from the currently visible value on a burst. Skip intermediate frames when delayed, settle to the exact integer and reserve the larger of the old and new widths before starting. Reuse Avalonia’s animation frame scheduling only while moving. Keep shell measurement, provider reads, disk I/O and window resizing out of animation frames.
- [ ] Render the first reading, provider changes, decreases and restored windows immediately. Stop the frame timer when settled or concealed. Verify no frames run at idle, no growing event backlog and settlement within one frame of the selected duration after the final increase. Compare idle CPU against v0.8.0 with identical fixtures. Commit.

## 3. Separate usage windows by provider

**Files** · `src/Usage.cs`, `portable/Desktop/TrackerService.cs`, `DashboardPresentation.cs`, `MainWindow.axaml`, `tests/Tests.cs`, `portable/ProviderTests/Program.cs`.

- [ ] Write failing tests for distinct provider resets, a single 5h or weekly window, 0%, 100%, absent or invalid fields, late reports, an expired reset and a disabled provider.
- [ ] Keep the Codex local parser and its existing Mini/Compact behavior. Expose allowance snapshots keyed by provider alongside the existing combined token view. Match 300 and 10,080 minutes by duration. Never add or average percentages across providers. Ignore unrelated spend or model caps.
- [ ] Expose a shared selector for Auto, 5h and Weekly. Auto prefers a reported 300-minute window and falls back to 10,080 only if five hours is absent. A temporarily expired 5h reading stays in its own pending state. Explicit choices never swap silently. Use `remaining = 100 - clamp(used, 0, 100)` only for finite reported values. Test 0%, 30%, 100% used yielding 100%, 70%, 0% left. Show provider, window, remaining percentage, reset and freshness on Overview. Mark reports older than 15 minutes as older snapshots. At reset, replace the old percentage with **Awaiting update**. An unsupported plan shows **Not reported**. Use a clock supplied by the tests.
- [ ] Keep any on-demand refresh through the [Codex app server](https://developers.openai.com/codex/app-server/) separate from the default local collector. Do not start another service just to refresh a label. Verify existing model totals, CSV and history remain unchanged. Commit.

## 4. Verify Claude Code data before adding setup

**Files** · Proposed `portable/Core/ClaudeAllowance.cs`, `portable/Desktop/TrackerService.cs`, `Program.cs`, `portable/ProviderTests/Program.cs`.

- [ ] Validate [Claude Code status line fields](https://code.claude.com/docs/en/statusline) with synthetic JSON first. Read only `rate_limits.five_hour` and `rate_limits.seven_day`, their `used_percentage` and Unix `resets_at`. These may be absent until an eligible account has received a response. Never convert gateway spend limits into token percentages.
- [ ] Test absent, malformed, fractional and out-of-order reports. Prove that unrelated fields, prompts, paths and credentials are never retained. Prefer an existing supported report when available.
- [ ] Offer **Settings → Usage → Connect Claude Code** with a preview of the change, explicit opt-in, an integration status and disconnect. With an existing status command, ensure it receives the original input exactly once and preserves its visible output. If safe composition cannot be verified, offer manual integration without writing to the configuration. Back up the affected setting locally before changing it. Undo only the integration’s own change and preserve subsequent user edits. A short-lived input handler must run before the desktop instance gate. Atomically save only validated limits, reset times and observation time. Never silently replace a custom status command. If integration is unavailable, keep Claude token counting independent and explain the missing bars.
- [ ] Verify on an eligible installation when available. Record fixture-only coverage separately. Commit.

## 5. Build the optional bars and Settings preview

**Files** · `portable/Desktop/TrackerService.cs` preferences, `MainWindow.axaml`, `WidgetSettings.cs`, `TaskbarCounter.cs`, `DesktopVerification.cs`.

- [ ] First test old preferences with no new keys. Default to the existing number-only layout. New taskbar options must round-trip independently of Mini, Compact and Tiny.
- [ ] Add **Settings → Taskbar** with a live sample preview and reset-to-defaults action. Offer provider toggles, Auto/5h/Weekly per provider, remaining by default with optional used view, percent labels, order, color, width, thickness, gap, number size, animation on/off and duration. Inherit the existing count-up preference unless explicitly overridden. Reduce motion always wins. Keep controls relevant to the selected layout. Allow disabling bars without changing providers in the token total.
- [ ] Fit the requested layout inside measured space. Shorten the bars first, then remove optional percentage text. Keep provider and period labels whenever their bars are visible. Collapse to the number when necessary, then hide if even that would overlap buttons. Preserve the user’s requested settings through temporary changes. Use a dash for unavailable data and show the reason on hover. Never present missing data as an empty 0% bar. Give accessible names and use labels as well as color.
- [ ] Verify one or two providers, both windows, disabled inputs, no valid data, light/dark taskbars, changing digit width and settings edits while visible. Confirm changes appear without restarting. Commit.

## Verification and handoff

Run each relevant test before and after its change. Use the repository root and the existing PowerShell scripts.

```powershell
dotnet run --project portable/Tests/Odometer.Tests.csproj -c Release
dotnet run --project portable/ProviderTests/ProviderTests.csproj -c Release
dotnet build portable/Desktop -c Release
./portable/verify-desktop.ps1 -Executable (Resolve-Path ./portable/Desktop/bin/Release/net10.0/PlayDoTokenOdometer.exe).Path
```

Check Windows on a real interactive desktop in addition to synthetic layout tests. Check both Mac builds for dashboard and settings regressions. Save synthetic evidence, test results, measured idle cost and any unverified configurations. Resume from the first unchecked item after a restart. A future public release should follow `docs/RELEASING.md` and test Setup before promotion.
