# Tasks

## 1. Tray artwork

- [ ] 1.1 Create and embed five Light-taskbar ICOs alongside the five existing Dark-taskbar ICOs. Inspect both palettes' 16 px and scaled frames for outline, inset, fill, and bolt legibility. Verify the build contains all ten tray resources and still uses the fixed teal executable icon.

## 2. Windows mode and tray presentation

- [ ] 2.1 Read and watch the per-user Windows mode setting. Verify Light and Dark mapping, fallback when the setting is unavailable, recovery when it becomes readable, and that app-mode-only changes do not switch palettes.
- [ ] 2.2 Resolve artwork from the selected palette and cached battery variant on the UI thread, including initial neutral display, battery updates, resume, and taskbar recreation. Stop the watcher during tray shutdown. Extend the tray smoke coverage to exercise both palettes with a controlled mode source and verify that a mode-only change updates the icon while preserving the tooltip and requires no new battery read. Keep the existing Exit and session shutdown checks.

## 3. Windows integration

- [ ] 3.1 Run `dotnet test Vire.slnx` and the opt-in tray smoke suite in an interactive Windows session. In Windows 11 Settings, test both mixed-mode combinations at launch, switch Windows mode in both directions while Vire runs, and change only app mode. Verify the icon in the tray and overflow, and confirm that restarting Explorer restores the current state and palette.

## Workflow follow-up

- Sync the completed `battery-state-tray-icons` delta before syncing this delta.
