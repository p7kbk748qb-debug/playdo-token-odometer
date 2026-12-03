---
name: PlayDo’s Token Odometer
description: A customizable native desktop instrument for observed AI token usage.
colors:
  canvas: "#171C23"
  surface: "#222A34"
  text: "#F0F3F8"
  muted: "#A9B6C6"
  accent: "#FFBD69"
  signal: "#76D8E5"
  stroke: "#475363"
typography:
  counter:
    fontFamily: "Inter"
    fontSize: "76px"
    fontWeight: 600
  heading:
    fontFamily: "Inter"
    fontSize: "22px"
    fontWeight: 600
  section:
    fontFamily: "Inter"
    fontSize: "15px"
    fontWeight: 600
  metric:
    fontFamily: "Inter"
    fontSize: "22px"
  caption:
    fontFamily: "Inter"
    fontSize: "11px"
  body:
    fontFamily: "Inter"
    fontSize: "13px"
rounded:
  control: "8px"
  panel: "12px"
  widget: "14px"
spacing:
  compact: "8px"
  group: "12px"
  section: "18px"
  panel: "22px"
  page-group: "28px"
components:
  button:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.text}"
    rounded: "{rounded.control}"
    padding: "9px 14px"
  panel:
    backgroundColor: "{colors.surface}"
    rounded: "{rounded.panel}"
    padding: "{spacing.panel}"
---

# Design System: PlayDo’s Token Odometer

## Overview

**Creative North Star: "A desktop readout"**

The owner selected charcoal surfaces, crisp typography, cyan signals and amber numerals. This is a native operating tool for Windows and macOS: exact data, clear states and direct controls lead the presentation. Preserve the transparent gauge identity while allowing users to choose their own palette, typography and desktop layout.

**Key Characteristics:**
- Exact token totals with supporting detail kept subordinate.
- A persistent toolbar, ruled report sections, and native window controls.
- Ten coordinated presets with independent interface and number fonts.
- Optional, bounded motion that respects reduced motion and hidden windows.

## Colors

The frontmatter records the default Graphite palette. Semantic roles, rather than fixed Graphite colors, govern controls and dynamically built data views. Each preset in `portable/Desktop/Themes.cs` supplies its own Canvas, Surface, Text, Muted, Accent, Signal and Stroke values; Arctic and Paper also use the native light theme variant.

- **Accent:** the exact counter and selected preset outline.
- **Signal:** activity, usage bars and chart observations; the current-day bar uses Accent.
- **Canvas and Surface:** the main working area and tonal containers/navigation rail.
- **Text and Muted:** primary information and supporting labels.
- **Stroke:** dividers, control outlines and subdued chart tracks.

## Typography

Inter is bundled and addressed explicitly as `fonts:Inter#Inter`; a plain installed-family name must not stand in for the embedded collection. Interface and number fonts are independent user choices. The frontmatter describes their default roles, not a restriction on customization.

Page headings use the heading role; section headings use medium or semibold text at 16–17 DIP. Supporting metrics use the metric role, provider totals use 18 DIP, and secondary labels use 10–12 DIP. The exact dashboard count scales down inside a viewbox rather than rounding or clipping.

List available installed families with broad serif, sans, monospace and display choices. Font names preview their own family; preset names and number samples use their preset pair. Missing families fall back without background downloads. Font templates must accept the empty item passed during native popup recycling. Test real opening, end-of-list selection and reopening, not just isolated labels.

## Layout

Measurements in this native system are device-independent pixels (DIP); `px` in the portable token frontmatter denotes that native scale.

Overview, Providers, Appearance and Settings sit in the top toolbar with a separate window-layout picker. Navigation stays in view while the page scrolls. The content uses 28 DIP side margins and a 1160 DIP width cap. Mini and Tiny shortcuts sit in the toolbar beside the layout picker. Below 900 DIP the toolbar drops the product name and keeps the icon. Sections are separated by 28 DIP. Numerals use tabular figures so a climbing total never shifts width.

Overview starts with the exact total and input, output and cache detail. The seven-day chart follows immediately, with a separate allowance report beside it at 900 DIP and wider when Codex is enabled. At narrower widths the allowance stacks. Provider totals and model attribution follow the chart. The provider page presents one ruled row per source with its state, folder and actions together.

Appearance puts presets first, followed by a live counter preview and custom controls. The gallery has five columns at 920 DIP and above, four below. The preview and customization controls stack on narrower windows. Settings groups widget placement, widget content, local data and motion.

## Elevation & Depth

Use flat tonal layering and thin dividers rather than decorative shadows. The toolbar is a Surface against the Canvas. Unselected destinations are Muted. The selected destination uses Text, SemiBold weight and a 2 DIP Signal underline. The total readout is the only filled panel on Overview; every other report, on every page, sits on the Canvas under a 1 DIP top rule. Native Fluent controls provide hover, pressed, disabled and keyboard-focus feedback. Keep these states intact when applying semantic palette resources.

## Shapes

Controls use the control radius, panels the panel radius, and desktop widgets the widget radius. Borders are thin. The toolbar uses labeled controls and a single bottom divider. The gauge remains the application’s identity asset.

## Components

**Appearance studio.** The counter specimen previews the effective palette, typefaces, number ink and face detail. The preset gallery shows the palette and type in each tile. Saved looks store just these visual choices. Their application, and a visit to the studio itself, must preserve recording, layout, widget background, corner, motion and provider settings.

**Readout face.** The dashboard and specimen share a static native print behind the number. Graphite, Instrument and Arctic use dial graduations. Winter and Blueprint use a drafting grid. Terminal and Aurora use dots. Paper and Sunset use rules. Hazy leaves the print plain. A user can override the print independently of the palette. Widgets carry the chosen ink and number font into their existing Solid, Glass or Clear surround.

**Desktop views.** Preserve Dashboard, Compact, Mini and Tiny. Tiny is a 300 × 68 DIP number-first, borderless, draggable view with small hide/expand actions. Mini and Compact retain independent content choices. Widget backgrounds offer Solid, Glass and Clear. Glass uses a static theme-tinted gradient at 100/255 to 55/255 alpha with a subtle 1 DIP outline; text stays opaque. Clear removes the background, border and action-button fills. The background choice is available in Settings and the widget’s right-click menu; legacy transparency preferences retain their previous appearance.

**Observed usage.** The daily chart uses actual selected-provider aggregates. A missing report is distinct from a verified observation; tooltip and coverage text retain that boundary. Model rows pair exact counts with relative share and expand beyond the initial five. Cached input remains a subset of input.

**Account allowance.** Show the locally reported windows separately, with percentage used, reset information and snapshot freshness. Expired or missing reports must remain explicitly labeled. These snapshots are separate from token totals and do not imply billing or subscription-credit access.

**Motion.** Interface transitions and chart effects are optional. Their native 220 ms cubic ease-out sequence uses an already-visible page fade and chart scale, without a continuous decorative loop. The optional token count-up remains a separate 300 ms effect. Reduce motion overrides both. Hiding/minimizing the window stops refresh, count-up and interface-effect timers; leaving Dashboard settles its interface effects.

## Do's and Don'ts

### Do:
- **Do** preserve all providers, themes, font choices, window modes, transparency, exports and widget controls during visual refinements.
- **Do** use semantic palette resources in both XAML and dynamically built controls.
- **Do** verify native font popups, light/dark presets, narrow layouts and hidden/reduced-motion states.
- **Do** distinguish not detected, unselected, importing, tracking, expired and unavailable states.

### Don't:
- **Don't** add background font downloads or continuous decorative animation.
- **Don't** round the primary exact token count to make it fit.
- **Don't** present account allowance as token totals, subscription credits or billing data.
- **Don't** imply support for web conversations or account integrations that the local reports do not provide.
