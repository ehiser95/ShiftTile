# ShiftTile

Hold **Shift** while dragging a window to snap it into one of ten layouts on Windows 11. Then click a live preview to put another app beside it.

[![Download ShiftTile for Windows](docs/download.svg)](https://github.com/ehiser95/ShiftTile/releases/download/v1.0.0/ShiftTile-Setup-1.0.0-x64.exe)

**Windows 11 x64** · [Version 1.0.0](https://github.com/ehiser95/ShiftTile/releases/tag/v1.0.0) · [All releases](https://github.com/ehiser95/ShiftTile/releases)

## Install

1. Download and run [ShiftTile-Setup-1.0.0-x64.exe](https://github.com/ehiser95/ShiftTile/releases/download/v1.0.0/ShiftTile-Setup-1.0.0-x64.exe). The installer is unsigned, so Windows may show a publisher warning.
2. Leave **Start ShiftTile when I sign in to Windows** checked if you want it to run automatically.
3. Select **Launch ShiftTile** and finish setup. Look for the ShiftTile icon in the system tray, including under the hidden icons arrow.

## Put two windows side by side

### 1. Snap the first window

Drag a resizable window by its title bar and hold <kbd>Shift</kbd>. Move the pointer to the monitor you want to use. Hover over the first layout at the top for two equal halves, then move into the left half.

When the left half turns teal, **release the mouse button first**, then let go of Shift. You can also drop directly on a section of a layout thumbnail.

![ShiftTile highlights the left half of the screen in teal and shows ten layout thumbnails above a sample itinerary window.](docs/choose-zone.png)

### 2. Pick the second window

Click a preview in the empty half to move that window into place. In this example, clicking **Trip budget** puts the budget beside the itinerary. Scroll to see more windows, or press <kbd>Esc</kbd> to leave the space open.

![The itinerary fills the left half. The right half shows live previews of a trip budget, packing list, forecast and cafe shortlist.](docs/choose-window.png)

For thirds, quarters and other layouts with multiple neighboring zones, select a destination tab above the previews before choosing a window. ShiftTile remembers the last layout you used.

## Controls

| To do this | Use this control |
| --- | --- |
| Continue dragging without snapping | Release Shift before the mouse button |
| Cancel the drag | Press Esc while dragging |
| Skip the second window | Press Esc or click the gallery background |
| Turn off the preview gallery | Right-click the tray icon and uncheck **Choose a second window** |
| Set a layout, pause snapping or exit | Right-click the tray icon |

## Troubleshooting

- **No gallery appears.** Check that **Choose a second window** is enabled and another resizable window is open. The full-area layout has no neighboring zone.
- **A window will not fit or shows no preview.** Some apps enforce minimum sizes, restrict live previews or run with higher privileges than ShiftTile.
- **Updating or removing ShiftTile.** Exit from the tray menu first. Run the new installer to update, or go to **Settings → Apps → Installed apps → ShiftTile** to uninstall.

## Build from source

On Windows 11 x64 with the .NET Framework 4.x compiler and Inno Setup 6 installed, run `.\build.ps1` in PowerShell from the repository root. The application and installer appear in `dist`.
