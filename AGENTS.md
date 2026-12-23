# AmbiBack PC - Agent Guide

AmbiBack PC is a C# .NET Framework WinForms app (`AmbiBack.PC.sln`). It captures the Windows desktop with DXGI desktop duplication and streams the colors to AmbiBack controllers and other lights (Hue, WLED, Govee, OpenRGB, Nanoleaf, LIFX).

## Versions and releases

- **The version in the repository is the next version, still in progress.** It is set in `Properties/AssemblyInfo.cs` (`AssemblyVersion` and `AssemblyFileVersion`, e.g. `1.1.2.0`).
- **Every build of that version is an intermediate version.** CI (`.github/workflows/ci.yml`) and local builds use the first three parts from `AssemblyInfo.cs`; the fourth part is the CI run number (or `-BuildNumber` locally). For example, `1.1.2.17` is the 17th intermediate build of 1.1.2.
- **A version is only final when its tag `v<version>` is pushed** (e.g. `v1.1.2`). The tag starts `.github/workflows/release.yml`, which builds, runs the Hue self test and publishes the GitHub release with the setup and the portable ZIP.
- "Make version X" means: set `AssemblyInfo.cs` to X. Push the tag only when the user asks for the release.
- After a release, set `AssemblyInfo.cs` to the next version when the user asks for it.
- Pushing an existing tag again (force) rebuilds and replaces that release. Do this only when the user asks for it.

## Build and test

- Release package: `installer\build-installer.ps1 -Version <x.y.z> -BuildNumber <n> -OutRoot <folder>`. It builds with warnings as errors, runs `AmbiBack.exe --hue-selftest`, and creates the setup and the ZIP. `AssemblyInfo.cs` is patched only for that build and restored afterwards.
- Quick self test of any build: `AmbiBack.exe --hue-selftest "<report.txt>"`. Exit code 0 means pass.
- Only one instance of the app runs. Ask the user to close the installed app before GUI tests; never kill it.

## Logs

- Release builds write errors and events to `ambiback.log` in the data folder: the program folder when it is writable, otherwise `%LOCALAPPDATA%\AmbiBack\PC`. The log is moved to `.old` at 1 MB.
- `CGlobals.LogEvent(...)` writes events that belong in that log. `CGlobals.DebugOutput(...)` is debug output only; its facility "Error" (exceptions) also reaches the log.
- Expected failures, such as COM ports that are not controllers, must not be logged as errors.

## Main window

- Sidebar (`frmMain.Systems.cs`): *Light* page (`frmMain.Light.cs`) and one page per system (`DeviceFamily` in `frmMain.Devices.cs`). `LVDevices` is the master list of all devices; the lists of the pages only show parts of it.
- *Easy* / *Expert* is `advancedMode` (setting `bAdvancedMode`). Expert must show everything; Easy only hides, it never changes a value.
- Common brightness and look are applied last, in `LightLook`, and never change the settings of a device.
- A device linked to several monitors follows them together (`frmMain.Monitors.cs`): its frame is a `ScreenSpan`, one picture joined from the monitors' frames; a stopped monitor is black in it. `CDevice.Areas` (`ScreenAreas`, sectors per monitor) are the areas chosen for a one-color lamp; empty means the usual areas. Assign with `AssignMonitors`, never with `AmbiMonitor.AddDevice` alone. Single Hue lights follow monitors through the PC group, which is linked to all monitors its lights need.
- Device and capture threads must not wait for the window: their events use `BeginInvoke`. The window waits for these threads when it stops them, so an `Invoke` there deadlocks.

## AmbiBack device window and web app

- `frmDeviceAmbiBack` has the views of the AmbiBack Manager for Android: *Quick Control* (native, `AmbiBackApi` + `DeviceControls.cs`), *Full Control* (the AmbiBack web app) and *Web Interface* (the controller's own page).
- The web app is the build of the `ambiback-ui` repository in `webui\` (index.html, icon.svg, assets\). It is served from that folder on the device's origin (`http://<device>/ambiback-pc-ui/`, WebView2 `WebResourceRequested`), so it needs no CORS and no internet. To update it: `npm run build` in ambiback-ui, then replace `webui\index.html`, `webui\icon.svg` and `webui\assets\*` with the files from `dist\`.
- A phone running the app AmbiBack Cam answers the device search like a camera controller (device type `AmbiBack_Cam_Phone_Controller`), but its web server is not on port 80. Its discovery packet has the extra key `HttpPort`; `CDeviceAmbiBack.HttpPort` keeps it and `CDeviceAmbiBack.HttpHost` (`ip` or `ip:port`) is what every HTTP URL to a device is built from. Never build such a URL from `GetIPAddress()` alone.
- Quick Control uses the same firmware calls as the Android app: `/getparamatersasjson`, `/getstatusasjson`, `/setcolormode`, `/setcolor`, `/setparam` (ranges: brightness 0-255, ambientpreset 0-15, speed 1-10, intensity and health depth 1-100).

## Microsoft Store (MSIX)

- `installer\build-msix.ps1` packs the staging folder of `build-installer.ps1` as MSIX (manifest template `installer\msix\AppxManifest.xml`). Store identity from the repository variables `MSIX_*`; details in `docs\store\README.md`.
- `AppPaths.IsPackaged` is true in the package: data always in `%LOCALAPPDATA%\AmbiBack\PC`, autostart through the package's startup task (no Run key), no setup hand-over.
