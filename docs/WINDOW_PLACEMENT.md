# Window placement across devices

The main window and custom desktop popups use shared `ScreenAwareWindow` behavior. No user-specific resolution, monitor name, monitor count, DPI or arrangement is configured in the code.

- Read the active monitor's working area at runtime, excluding taskbars/docks. Constrain the complete frame, including native decorations and a small margin.
- Use `Window.DesktopScaling` for positioning conversions. Do not substitute rendering/screen scale: these coordinate systems can differ. Avalonia's pinned [macOS backend](https://github.com/AvaloniaUI/Avalonia/blob/12.2.1/src/Avalonia.Native/TopLevelImpl.cs) exposes desktop scaling separately from rendering scaling.
- Select the main window's monitor using its title-bar origin. A large saved window must not select another monitor only because its oversized frame overlaps more of that display. This origin rule applies only to initial placement.
- Recalculate on opening, DPI changes, monitor/work-area changes, movement to another monitor and restoration to normal state. Unsubscribe screen notifications when the window closes.
- Fit restored bounds once without leaving persistent native maximum-track constraints. Clear layout minimums for maximize/fullscreen.
- Coalesce movement/DPI bursts for 250 ms and respect Windows native move/resize loops. After startup, use the actual OS-selected monitor; title-bar-origin selection during an active DPI transition can fight OS placement.
- Correct an already-maximized Windows frame only when it does not match its current work area. Measured visible/outer frame insets preserve invisible resize borders. Do not toggle restore/maximize or change activation/Z-order.
- Normal main-window layouts retain independent gallery/sidebar scrolling. If the logical work area is smaller than the workspace's minimum layout, use a bounded scrollable root so controls remain accessible while the gallery still has a finite viewport.
- Custom popup forms reflow/scroll within their bounds; image/comparison grids remain bounded. Native system pickers are controlled by the operating system. Mobile uses available host bounds for shared flyouts rather than desktop monitor coordinates.

## Verification

`PopupBoundsTests` covers scales from 100% to 300%, fractional scaling, portrait layouts, side taskbars, negative/offset monitor coordinates, large resolutions and control reachability. `MainWindowBoundsTests` covers oversized saved sizes, normal/compact root layouts and reachable header controls.

Windows packaged startup writes `artifacts/STARTUP_WINDOW_BOUNDS.json` through the smoke script. The script requires a fresh report and fails if the actual frame extends outside its target working area. The report records window positioning/rendering scales, frame, position and connected monitor work areas. It supplements simulated geometry tests with native geometry measurements; it is not a screenshot or a guarantee for untested operating systems/hardware.

Keep native Windows/macOS/Linux/device validation distinct. A successful two-monitor Windows check does not establish native macOS/Linux, Android/iOS or every future display configuration. See [PLATFORM_FIX_STATUS.md](PLATFORM_FIX_STATUS.md) and the versioned build reports for executed evidence.

## Troubleshooting a report that persists after an update

Check the running executable/installed file version first. A verified investigation found the installed copy still at 0.4.24.424 even though 0.4.25 downloads were present. Close the old app, run the newer installer, relaunch and check Settings. Keep shipped package evidence separate from later diagnostic source changes.

Starting in 0.4.26, diagnostic instrumentation samples native Windows GetWindowRect bounds through startup, maximize/restore and minimize/restore. Maximized visible DWM bounds must fill the working area, with checks on additional connected monitors. The non-Windows fallback uses Avalonia positioning units; the Windows native read is platform/handle guarded.
