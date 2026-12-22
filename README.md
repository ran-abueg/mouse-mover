# Mouse Mover

A small Windows desktop app with smooth random movement, optional scrolling, speed/time sliders, and an automatic safety stop. No packages or installation required on Windows 10/11 with .NET Framework 4.x.

1. Double-click **MouseMover.exe**, or **Start Mouse Mover.cmd** to build and launch it.
2. Drag **Time between moves** to choose a pause of 1 to 300 seconds. The selected value appears above the slider.
3. Drag **Movement speed** from **Slow** to **Fast** (levels 1 to 10). Higher levels make the pointer glide faster, approximately 200 to 2,000 pixels per second.
4. Leave **Also scroll randomly up or down** checked to scroll 1 to 3 wheel notches in a random direction after each completed move, or uncheck it for movement only.
5. Click **Start**, then leave the mouse still. The first glide starts immediately. Each completed glide is followed by your chosen pause before the next move.
6. **Move your mouse yourself to stop automatically.** This cancels the glide and pending scrolling, including while minimized. It stays stopped until you click **Start** again. You can also click **Stop**, press **Escape** while the window is focused, or close the window.

Adjust the sliders before starting: moving your mouse to change a setting during a run triggers the safety stop. The app distinguishes its own generated movement from outside movement; other programs that move the pointer also trigger the stop. If the safety monitor cannot start, movement will not start.

Minimizing the window keeps movement running if you do not move the mouse yourself (for example, use the keyboard to minimize). Each glide goes to a random position on the monitor containing the pointer, at least 40% of the usable movement area's diagonal away from its starting position. Destinations stay slightly inside the screen edges and avoid the taskbar. The app keeps Windows and the display awake while running. Stopping or closing releases the awake request; your normal power settings apply again.

The app starts stopped. It does not click or type. To scroll a page, keep that page open and preferably maximized. After starting Mouse Mover, use **Alt+Tab** to switch to your page without moving the mouse. Windows sends scrolling to the active window or the window under the pointer, depending on your mouse settings. Scrolling may have no effect over non-scrollable content or at the top/bottom of a page.

Loggy3 may use its own idle detection, so mouse movement cannot guarantee its active status. Movement can be blocked by the Windows lock screen or applications running with higher privileges.

## Build

Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`.

The build embeds the custom pointer icon from `assets\mouse-mover.ico`; the same icon appears on the app window. Artwork and regeneration instructions are in [assets/README.md](assets/README.md).

## Check

From PowerShell, run:

```powershell
$result = Start-Process -FilePath .\MouseMover.exe -ArgumentList '--smoke-test' -Wait -PassThru
$result.ExitCode
```

An exit code of `0` means the checks passed. The check validates random destinations across different screen layouts, actual slow/fast gliding, time slider limits, repeated movement, scrolling, stopping/restarting/closing, and safety input classification. It sends untagged external movement through the Windows mouse hook to verify automatic stopping both during a glide and between moves while minimized, and verifies that neither movement nor scrolling restarts automatically. A separate test window checks actual upward/downward scrolling. It restores the pointer position afterward. Avoid moving the mouse during the check.
