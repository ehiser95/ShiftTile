# ShiftTile

ShiftTile brings Shift-drag window tiling to Windows 11 x64. Ten layouts cover halves, thirds, quarters, stacked panes and the full work area.

## Install

Download the setup executable from GitHub Releases. Exit ShiftTile from its tray menu before installing or upgrading. Setup installs for your Windows account and offers to launch at sign-in. Remove it from Windows Settings under Apps > Installed apps. The setup executable is unsigned.

## Use

Drag a resizable window by its title bar and hold Shift. Hover over a layout thumbnail to change the grid. Release the mouse while holding Shift to place the window. Release Shift first to move normally.

Click a live preview to place another open window beside the first. Scroll for more previews. If several adjacent zones are available, use the tabs to switch destinations. Press Escape or click the background to dismiss. Right-click the tray icon to disable **Choose a second window**, pause snapping or exit.

ShiftTile uses its own layouts and Windows desktop thumbnails. Some apps restrict previews, enforce minimum window sizes or run at a higher privilege level, which can prevent resizing.

## Build

On Windows 11 x64 with the .NET Framework 4.x compiler and Inno Setup 6 installed, run `.\build.ps1` in PowerShell. Find the application and installer in `dist`.
