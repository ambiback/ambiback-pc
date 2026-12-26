# Quick start

**English** · [Deutsch](../de/quick-start.md) · [User guide](../user-guide.md)

From download to light on the wall in a few minutes.

![The AmbiBack PC main window](../images/main_en.png)

## 1. Install

Download `AmbiBack-PC-<version>-setup.exe` from the [releases page](https://github.com/ambiback/ambiback-pc/releases/latest) and run it. If SmartScreen warns, click **More info › Run anyway**. Details: [Installation](installation.md).

## 2. Start and allow the firewall

On the first start, allow AmbiBack on **private networks** when Windows Firewall asks. AmbiBack then searches for devices on its own.

## 3. Add your lights

Click **Add System** on the left and choose your lights. AmbiBack shows the steps:

![Setting up a system](../images/system_setup_en.png)

- **AmbiBack controller (LED strip):** it appears on its own after the search, on the page **AmbiBack** (green dot = online). If not, click **Add AmbiBack…** and enter its IP address. A new controller without Wi-Fi: connect it over USB, right-click it and choose **Connect to Wi-Fi…**. Details: [AmbiBack devices](ambiback-devices.md).
- **Philips Hue:** click **Bridge, Lights and Areas…**, press the link button on the bridge, click **Connect** within 30 seconds, then tick your lights and their places in **Choose Lights** and click **Apply**. Details: [Philips Hue](philips-hue.md).
- **WLED, Govee, OpenRGB, Nanoleaf or LIFX:** prepare the light (e.g. LAN Control for Govee, the SDK server for OpenRGB), then it is found on its own or added by its address; a Nanoleaf is paired with its power button. Details: [Network lights step by step](network-lights.md).

## 4. Link lights and monitor

For a new light AmbiBack asks which monitor it should follow. Choose it and click **Apply**. Or do it later on the Light page:

1. Click **Light** on the left. Your monitors are at the top, arranged as in Windows.
2. Click a lamp in the list, then the side of the monitor where it stands. For an LED strip click the whole monitor. For Hue the *Choose Lights* assistant has already done this.

More about it: [Light page](main-window.md#light-page).

## 5. Start

Click **Start All** in the toolbar, or the start symbol below a monitor. The lights now follow the picture.

## 6. Fine-tune

- Set the brightness and the look (*Calm*, *Normal*, *Vivid*) for all lamps on the [Light page](main-window.md#light-page).
- For an LED strip, open its system, select it and set the number of LEDs and where the strip starts on the monitor card ([Monitors and screen areas](main-window.md#monitors-and-screen-areas)).
- Need more control? Each lamp has levels for its colors and smoothing on its page; **Expert** has sliders for exact values ([Settings](settings.md)).
- In [Options](settings.md#options), set whether AmbiBack starts with Windows and hides in the notification area.

Something not working? See [Troubleshooting](troubleshooting.md).
