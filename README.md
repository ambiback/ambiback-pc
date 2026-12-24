# AmbiBack PC

**English** · [Deutsch](README.de.md)

Ambient light for your Windows PC. AmbiBack PC captures what your monitors show and sends the colors in real time to AmbiBack LED controllers, WLED and other DDP LED strips, Govee lights, Nanoleaf panels, LIFX lights, PC lighting through OpenRGB, and Philips Hue lights, so the picture seems to flow onto the wall.

![The AmbiBack PC main window](docs/images/main_en.png)

It is part of the [AmbiBack project](https://github.com/ambiback) and works with the [AmbiBack firmware](https://github.com/ambiback/ambiback-firmware).

## Download

**[Get AmbiBack PC from the Microsoft Store](https://apps.microsoft.com/detail/9N1PF699VFJQ)** – free, installs and updates automatically. Recommended.

Or get the latest version from the [releases page](https://github.com/ambiback/ambiback-pc/releases/latest):

- **`AmbiBack-PC-<version>-setup.exe`** – setup in German or English, installs without administrator rights.
- **`AmbiBack-PC-<version>.zip`** – portable version, just unzip.

Windows 10 or 11 is required. The files on the releases page are not code-signed, so Windows SmartScreen may warn on first start: click **More info**, then **Run anyway**.

## Quick start

1. Install and start AmbiBack PC. When Windows Firewall asks, allow it on **private networks**.
2. Add your lights: AmbiBack controllers, WLED devices, LIFX lights, Govee lights (with LAN Control on) and OpenRGB devices (with its SDK server started) are found on their own; for Philips Hue and Nanoleaf click **Add System** and follow the steps.
3. On the **Light** page click a lamp, then the side of the monitor where it stands, and click **Start All**.

Step by step with screenshots: **[Quick start](docs/en/quick-start.md)**.

## User guide

The [user guide](docs/user-guide.md) covers:

- [Installation](docs/en/installation.md)
- [Quick start](docs/en/quick-start.md)
- [AmbiBack devices](docs/en/ambiback-devices.md) – Wi-Fi setup over USB, LED layout
- [Philips Hue](docs/en/philips-hue.md) – Hue Entertainment, bridge, lights, areas
- [Network lights step by step](docs/en/network-lights.md) – tutorial for WLED, Govee, OpenRGB, Nanoleaf and LIFX
- [WLED and DDP](docs/en/wled.md), [Govee](docs/en/govee.md), [OpenRGB](docs/en/openrgb.md), [Nanoleaf](docs/en/nanoleaf.md), [LIFX](docs/en/lifx.md)
- [The main window](docs/en/main-window.md) and [settings](docs/en/settings.md)
- [Troubleshooting and FAQ](docs/en/troubleshooting.md) – firewall, SmartScreen, Hue

## Features

- Screen capture through DirectX with live preview, for one or several monitors; lamps and LED strips can also follow several monitors together
- AmbiBack controllers over Wi-Fi (UDP or TCP) or USB, found on their own on the local network
- WLED and other DDP receivers (ESPHome, Hyperion, ESPixelStick …) at up to 60 fps, WLED found over mDNS
- Govee lights over the Govee LAN API, without cloud or account: segment colors on models with DreamView, one color on any model
- PC lighting through the OpenRGB SDK: motherboard, RAM, graphics card, fans, LED strips, keyboards and more, as a strip around the screen or in one color
- Nanoleaf panels (Light Panels, Canvas, Shapes, Elements, Lines) over the Open API: every panel shows the picture at its place in the layout
- LIFX lights over the LAN protocol, without cloud or account: bulbs in one color, LIFX Z / Beam / Neon zone by zone around the screen
- Philips Hue through the Entertainment API: encrypted streaming at 25 to 50 fps, automatic bridge discovery, an entertainment area of its own from the lights you choose
- Easy mode with one brightness and one look (calm, normal, vivid) for all lamps; Expert mode with color balance, color boost, frame rate and smoothing per device
- A page of its own for every system, with the steps to set it up
- Start with Windows and run from the notification area
- German and English user interface

## Status

- Version 1.0. Philips Hue (Entertainment streaming, bridge discovery, own entertainment area) was tested against a real Hue Bridge v2. Other parts of the application are tested less after the migration.
- **Testers wanted:** WLED, Philips Hue and a Govee H619A strip (in *Segments* mode) are tested with the maintainer's own devices. OpenRGB, Nanoleaf and LIFX were built from the protocol descriptions and tested against simulated devices only. If you own one of them, please test and [report how it works](docs/en/network-lights.md#report-a-test). There is an issue per light: [Nanoleaf](https://github.com/ambiback/ambiback-pc/issues/69), [LIFX](https://github.com/ambiback/ambiback-pc/issues/70), [OpenRGB](https://github.com/ambiback/ambiback-pc/issues/71), [Govee](https://github.com/ambiback/ambiback-pc/issues/67), [other DDP receivers](https://github.com/ambiback/ambiback-pc/issues/68) (ESPHome, Hyperion, ESPixelStick) and [AmbiBack devices](https://github.com/ambiback/ambiback-pc/issues/66), see the [overview](https://github.com/ambiback/ambiback-pc/issues/58).
- AmbiBack devices have not been on sale for around five years. This project is for DIY use and further development, with no product support. More at [ambiback.de](https://www.ambiback.de/); the parts for a DIY build are on the [AmbiBack parts page](https://www.ambiback.de/en/diy/parts/).

## Security

Communication with AmbiBack, WLED/DDP and Govee devices and with the OpenRGB SDK server, Nanoleaf and LIFX is unencrypted on the local network, and the device API has no login. Run devices only on a trusted network. Hue streaming is encrypted (DTLS, AES-GCM), management commands to the bridge use HTTPS, and the bridge key is stored with Windows DPAPI.

## For developers

Building, setup, self tests, CI and releases: [docs/en/development.md](docs/en/development.md).

## Trademarks

Philips Hue, DreamScreen, WLED, Govee, Razer Chroma, OpenRGB, Nanoleaf and LIFX are trademarks or names of their respective owners. This project is not affiliated with them.

## License

Copyright (C) 2019-2026 Andre Lorbach

This program is free software under the [GNU General Public License version 3](LICENSE). It comes with no warranty. Third-party code keeps its own license, see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
