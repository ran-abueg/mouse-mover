# Mouse Mover icon

- `mouse-mover.png`: original transparent artwork generated with the built-in image generation tool.
- `mouse-mover.ico`: Windows icon containing 16, 24, 32, 48, 64, 128, and 256 pixel frames. Embedded into the executable by `build.ps1` and used by the app window.
- `build-icon.ps1`: regenerates the ICO from the PNG using Windows System.Drawing. Run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\assets\build-icon.ps1` from the project folder, then rebuild the app.

Generation prompt:

> Use case: logo-brand. Asset type: Windows desktop executable application icon for Mouse Mover. Create one polished square app icon: a large crisp white mouse-pointer arrow tilted toward the upper left, with two short white motion strokes beside it, on a rich blue rounded-square tile matching RGB 31,100,211. A subtle blue gradient gives depth but the symbol stays simple, bold, and recognizable at 16 pixels. Centered, nearly filling the square canvas with a small transparent outer margin. True transparent background outside the rounded tile. Straight-on flat graphic view, no perspective, no mockup, no text, no letters, no watermark, no extra objects. Output one icon only.
