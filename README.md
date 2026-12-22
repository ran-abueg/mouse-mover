# Mouse Mover

A small Windows desktop app with Start/Stop and an adjustable movement interval. No packages or installation required on Windows 10/11 with .NET Framework 4.x.

1. Double-click **MouseMover.exe**, or **Start Mouse Mover.cmd** to build and launch it.
2. Set **Move every** to your preferred number of seconds (1 to 86,400).
3. Click **Start**. The pointer moves immediately, then at your chosen interval.
4. Click **Stop**, press **Escape** while the window is focused, or close the window to stop.

You can change the interval while running. Minimizing the window keeps movement running. The app makes small alternating horizontal movements from the pointer's current location and keeps Windows and the display awake while running. Windows pointer speed settings may affect movement distance. Stopping or closing releases the awake request; your normal power settings apply again.

The app starts stopped. It does not click or type. Loggy3 may use its own idle detection, so mouse movement cannot guarantee its active status. Movement can be blocked by the Windows lock screen or applications running with higher privileges.

## Build

Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1`.

## Check

From PowerShell, run:

```powershell
$result = Start-Process -FilePath .\MouseMover.exe -ArgumentList '--smoke-test' -Wait -PassThru
$result.ExitCode
```

An exit code of `0` means the checks passed. This check briefly opens the window, moves the pointer, verifies repeated movement and interval changes, tests minimizing/stopping/restarting/closing, then restores the pointer position. Avoid moving the mouse during the check.
