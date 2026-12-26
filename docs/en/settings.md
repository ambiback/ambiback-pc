# Settings and options

**English** · [Deutsch](../de/settings.md) · [User guide](../user-guide.md)

## Device settings

Open the page of a system on the left and select a device. Its settings are below the list and take effect right away. *Easy* shows the name and, where there is one, the mode; everything else is in *Expert*. Brightness and look for all lamps are on the [Light page](main-window.md#light-page).

### Colors tab

Only in *Expert*.

| Slider | Effect |
| --- | --- |
| Red, Green, Blue | Share of each color in percent, e.g. to balance a tint of the LEDs or the wall. |
| Color boost | Strengthens the dominant color and dims the others; the light gets more saturated. |
| Value gain | Brightens dark pictures (above 100 %). |
| Maximum brightness | Upper limit of the brightness. |
| Minimum brightness | Lower limit, so dark scenes do not go completely dark. |

### Device tab

Connection, frames per second, smoothing and inner picture area only in *Expert*.

| Setting | Effect |
| --- | --- |
| Device name | Name of the device, where the device supports renaming. |
| Connection | *UDP* works on any Wi-Fi and is the default; *TCP* needs a stable Wi-Fi; *USB* for controllers connected directly. For a Govee light this row is *Mode*: [segments, single color or two bars](govee.md#choose-the-mode); for an OpenRGB device [strip or one color](openrgb.md#choose-the-mode); for a Nanoleaf [panels by their place or one color](nanoleaf.md#choose-the-mode); for a LIFX strip [zones or one color](lifx.md#bulbs-and-strips). Other network lights have no connection setting. |
| Frames per second | How often colors are sent. Hue streaming: 25 to 50. WLED/DDP: up to 60. Govee and OpenRGB: 30 by default. Nanoleaf: 20, up to 30. LIFX: 20. |
| Smoothing | Transition time between colors (not for Hue; the bridge smooths by itself). For WLED/DDP, Govee, OpenRGB, Nanoleaf and LIFX AmbiBack PC smooths before sending (Nanoleaf and LIFX: 100 ms by default). |
| Inner picture area (%) | How far the areas reach into the picture. For Hue areas and Nanoleaf: the size of the region around each light or panel. |

### Debug tab

In *Expert*, controllers with debug support also get the **Debug** tab (syslog output, device info, restart).

## Options

Click **Options** in the toolbar.

![Options](../images/options_en.png)

| Option | Meaning |
| --- | --- |
| Start hidden in the notification area | The window stays hidden on start; AmbiBack runs in the notification area. |
| Keep running in the notification area when the window is closed | The close button only hides the window. Exit with *File › Exit* or the tray menu. |
| Start AmbiBack when Windows starts | Adds this copy of AmbiBack to Windows startup. The line below shows which program Windows starts at the moment. If it is another copy, tick the box to start this copy instead. |
| Language | German, English or the Windows language. |
| Govee: API key | Optional: takes the names from the Govee Home app and the segments of strips ([Govee](govee.md#names-and-segments-from-the-govee-app)). **Check** asks Govee whether the key is valid. |
| Debug log | Writes a log for troubleshooting; empty = default path. Hue keys are never logged. |

**Tip:** for an ambient light that is simply always there, tick all three: start with Windows, start hidden, keep running when closed. Then click **Start All** once; AmbiBack remembers which monitors run.
