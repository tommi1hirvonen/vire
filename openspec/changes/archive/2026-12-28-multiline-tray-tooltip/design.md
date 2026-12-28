# Design

## Context

`BatteryTooltip.Format` generates the text that `BatteryMonitor` passes to the WinForms tray icon. The formatter tests check the text, and the tray smoke tests inspect the icon's text property. Explorer controls the presentation of the native hover tooltip.

## Goals / Non-Goals

**Goals**

- Verify line breaks in the formatted text and in the rendered Windows 11 tooltip.
- Keep the text within the existing 127-character limit.

## Decisions

- Join the displayed items in `BatteryTooltip.Format` with a single newline character (`\n`). Keep optional items out of the sequence when they are absent so each separator falls between two visible lines.
- Pass the formatted text through the existing `NotifyIcon.Text` path. It already supplies hover text and handles tray lifecycle events. Consider a different tooltip mechanism only if the native path fails the hover check.

## Risks / Trade-offs

- Explorer may render line breaks differently in the tray and its overflow. Verify both placements on an interactive Windows 11 desktop. If either placement collapses the lines, record the Windows build and the observed behavior before choosing a different tooltip mechanism.
