# Frosty Desktop v2

Frost starts in the corners of windows, curls around buttons and icons, and creeps along title bars and the taskbar. Short silver crystals grow out from those rims. A thin film moves into the open parts of each panel, gradually softening the image. The default freeze takes **68 seconds**. The layout stays visible under the ice, with optional glints after the growth stops.

[Original synthetic desktop](Sample.png) · [5 s](Preview/v2-05s.png) · [20 s](Preview/v2-20s.png) · [45 s](Preview/v2-45s.png) · [Frozen](Preview/v2-frozen.png)

[Watch the 6× time lapse](Preview/v2-growth.mp4) to see the ice travel around rounded controls on the [second synthetic desktop](Sample-ui.png). The video samples every quarter second from 0 to 68 seconds and plays at 24 fps with a one-second hold on the last frame.

## Try it with a synthetic image

Run this from the project directory in PowerShell. Press **Esc** or close the window to quit. The image stretches with the window.

~~~powershell
.\Test-Windowed.bat --image .\Sample-ui.png --time-scale 4
~~~

The build produces **FrostyDesktop.scr** and an identical **FrostyDesktop.exe**. Use the EXE for command-line tests so Windows file associations cannot change the arguments. The SCR is self-contained.

| Mode | Command |
| --- | --- |
| Resizable test | `.\FrostyDesktop.exe --windowed --image .\Sample.png` |
| Full screen | `.\FrostyDesktop.exe /s` |
| Settings | `.\FrostyDesktop.exe /c` or no arguments |
| Embedded preview | `.\FrostyDesktop.exe /p 123456` with an actual parent HWND substituted for 123456 |

- Without **--image**, the saver takes a single snapshot of the primary monitor before opening its window. The image may stay readable for much of the animation. The saver supplies no access control. A screenshot command without **--image** saves the real desktop to disk.
- **--image** accepts a local PNG, JPEG or BMP. When Windows denies capture in an isolated session, windowed and embedded previews can fall back to the bundled synthetic image. Full screen and offscreen modes report capture failures.
- Full screen hides the pointer and exits on a key, mouse button, wheel, movement beyond four pixels on either axis, loss of activation or a Windows session-lock notification.
- Windows supplies the decimal parent window handle for **/p**. The saver also accepts **/p:HWND** and **/c:HWND**. The preview fits the host, runs at 3× speed and closes with its parent.
- **Save** in the settings dialog writes duration (20–150 seconds), density (40–180%) and sparkling highlights to **%LOCALAPPDATA%\FrostyDesktop\settings.txt**. Defaults are 68 seconds, 100% and highlights on. Saved preferences from earlier builds still apply. Cancel leaves the file alone.

## Build and test

Use Windows 10 or 11 x64 with .NET Framework 4.8 and the Direct3D 11 runtime. Close running instances before rebuilding.

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Test-Render.ps1
~~~

The build uses the .NET Framework compiler under **%WINDIR%\Microsoft.NET\Framework64\v4.0.30319** and embeds the HLSL and Sample.png. No package restore, network services, installer or administrator rights are required. Build and tests leave Windows screensaver settings unchanged.

**Test-Render.ps1** uses Sample.png at 1920×1080 with seed 28, duration 68, density 100 and sparkle on. It refreshes the four v2 PNGs and [benchmark](Preview/benchmark.txt). It checks the original frame, reproducibility, option changes, corner timing, title bar, icon and taskbar rims, early text readability, inward film growth, final contrast and stable coverage after the duration.

Add **-Video** to the test command to also encode **Preview\v2-growth.mp4** from Sample-ui.png. This optional step uses FFmpeg with libx264 from PATH or the Gyan.FFmpeg WinGet package. It writes temporary PNGs under Preview and removes them after encoding. The output is 1280×720 H.264 in yuv420p. **Make-SampleUI.ps1** draws Sample-ui.png locally with System.Drawing if you want to regenerate the second sample.

## Reproducible offscreen renders

~~~powershell
.\FrostyDesktop.exe --image .\Sample.png --seed 28 --duration 68 --screenshot-at 5 .\early.png --screenshot-at 45 .\late.png
.\FrostyDesktop.exe --image .\Sample.png --benchmark .\timing.txt
~~~

**--screenshot-at** takes simulated seconds and a PNG path. Repeat the option to reuse the same growth map for several frames. The renderer uses the input resolution without displaying a window. Use an existing output directory. These are GUI executables, so PowerShell may return before the output is ready. The test script waits for each process.

Offscreen runs default to seed 28. Live runs vary the seed. Use **--seed 28** to repeat a live pattern. **--time-scale** affects playback only. **--duration 68**, **--density 100**, **--sparkle** and **--no-sparkle** override saved preferences for that run. Use identical settings, seed, input and GPU for pixel comparisons.

**--benchmark** measures growth-map preparation separately from 180 fully frozen frames with a final synchronized readback. The frame rate excludes capture, startup, PNG encoding and display presentation. The live renderer requests vertical sync. Results depend on the adapter, driver, resolution and image complexity.

## How the ice grows

1. **Program.cs** takes the snapshot or loads the image, hosts the Windows modes, handles input and session changes and runs the animation clock. **Settings.cs** implements the dialog and preferences.
2. **Contours.cs** computes Sobel gradients on the strongest color channel, thins them with non-maximum suppression and connects weak edges to strong ones by hysteresis. Long straight runs can qualify even at low contrast. A local Shi–Tomasi corner score and changes in direction separate sharp junctions and rounded shoulders from straight sides. Component size and the density of nearby edges reduce growth on lettering and busy textures.
3. The detector propagates arrival times over eight-connected contour pixels. **Growth.cs** thickens those paths into rims and anchors six-fold clusters to corners. It tests clearance along the edge normal, favors the more open side and grows short faceted arms with 60° forks. Each fork waits for its parent to reach it. The screen perimeter supplies additional seeds. A separate distance transform carries the film from borders into flat areas.
4. **Renderer.cs** uploads the desktop and a map of crystal relief, crystal arrival, film arrival and grain. Each frame is one Direct3D 11 triangle. **Ice.hlsl** derives surface normals, refracts the image and gradually increases blur and light scattering. Facet reflections and small animated highlights give the ice a silvery surface. WARP software rendering is available if hardware creation fails.

Detection works entirely from pixels, with no UI Automation dependency. High-contrast graphics in wallpaper can still catch frost, and very faint or interrupted borders may be missed. Small text becomes difficult to read late in the freeze. The image stays static even if the applications behind the saver change.

## Optional manual installation

To install it yourself, create **%LOCALAPPDATA%\Microsoft\Windows\Screen Savers** if needed and copy just **FrostyDesktop.scr** there. Open **Change screen saver** from Start, select **Frosty Desktop** (possibly listed as **FrostyDesktop**), and use **Settings** or **Preview** before applying your selection. If the file is missing from the list, that Windows configuration may not enumerate the per-user folder. Follow your IT administrator's approved screensaver installation procedure.
