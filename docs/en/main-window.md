# The main window

**English** · [Deutsch](../de/main-window.md) · [User guide](../user-guide.md)

![The AmbiBack PC main window](../images/main_en.png)

On the left you choose what you want to set: **Light** for everything together, or one of your **systems** (AmbiBack, Philips Hue, WLED, Govee, OpenRGB, Nanoleaf, LIFX). The *Light* page shows your monitors on top, arranged as in Windows, and the lamps below. On the page of a system the monitor cards are in the middle and the settings on the right.

## Toolbar

| Item | Meaning |
| --- | --- |
| Status dot and text | Green: AmbiBack is running, with the number of active monitors. Grey: not running. |
| **Find Devices** | Searches the network and the USB ports (`F5`). |
| **Add Device** | Adds a device by its address. The arrow next to it lists the systems. |
| **Options** | Start with Windows, language, log file (see [Options](settings.md#options)). |
| **Easy / Expert** | How much AmbiBack shows, see [Easy and Expert](#easy-and-expert). |
| **Start All / Stop All** | Starts or stops the ambient light on all monitors in use. |

The menu has more commands: *File*, *Devices* (among them Details, Wi-Fi, Remove Offline and Delete), *Tools* (Hue Bridge, calibration and demo videos), *View* and *Help*.

## Easy and Expert

New installations start in *Easy*. You can switch at any time; no setting is lost, and hidden settings stay in effect.

| | Easy | Expert |
| --- | --- | --- |
| Light page | Brightness, look, lamps on and off with the colors they show | also type, firmware and address; the checkboxes link devices to the selected monitor |
| Page of a system | Monitor, name, mode, LED layout; colors, smoothing and picture area in [levels](settings.md#levels-in-easy) | sliders with exact values, also the address, frame rate and connection |
| Debug tab | – | for controllers with debug support |

## Light page

At the top you see all monitors at their place, with a live preview. Behind them glows the light of your lamps. The symbol below a monitor starts or stops it.

**How to say where a lamp stands:**

1. Click the lamp in the list.
2. Click into the picture of the monitor, at the side where it stands. The boxes there turn blue.
3. If it covers several places, for example left and right, click the other sides too, also on other monitors. The lamp then shows the mix. Another click removes a side; without any side the lamp is off.

**Single zones:** each side has three boxes on the outside of the frame. Filled blue means: the lamp follows this zone. A click fills or empties a box, for example the left side plus *top left*. The pointer shows the name of the zone, and below the monitors you read where the lamp is now.

**Preview of the light:** while AmbiBack runs, the wall behind the monitors glows the way the light should look. With a lamp selected, exactly its zones glow in the color it shows right now; a lamp with one color glows the same everywhere, in the average of its zones. For an LED strip you see the colors all around the picture, and with nothing selected the light of all lamps together.

LED strips, controllers and Nanoleaf panels run around whole monitors. Click the monitors they should follow; several count as [one large picture](#several-monitors-together).

**Is the arrangement wrong?** AmbiBack takes it from Windows. **Show numbers on the monitors** shows its number on each monitor for a moment. **Change arrangement in Windows** opens the display settings: drag the monitors to where they really stand and click *Apply*. AmbiBack follows right away. Both links appear with more than one monitor.

- **Brightness** applies to all lamps together: *Dim* (25 %), *Medium* (50 %), *Bright* (75 %) or *Full*; a slider in *Expert*. *Full* (100 %) is the brightness set for each lamp.
- **Look:** *Calm* changes the colors slowly and softly, *Normal* follows the screen directly, *Vivid* makes the colors stronger than on the screen.
- **Lamps:** the checkbox switches a lamp on or off. A lamp you switch on again returns to its last monitor; a lamp without one goes to the selected monitor. The small color field shows what the lamp shows at the moment.
- **Monitor and place of the selected lamp:** the boxes to the right of the list do the same: which monitor the lamp follows and where it stands, e.g. *Left*, *Left and right*, *Top*, a corner or *All around*. With several monitors, the place applies to each of them. LED strips have no place but their LED layout on the page of the system.

Settings of a single lamp still apply; brightness and look are added on top.

## System pages

Each system has a page of its own:

![The page of a system](../images/system_page_en.png)

- **At the top** are the commands of the system: add a device, find devices, and the guide.
- **The list** shows the devices of this system with monitor and status (green dot = online, blue dot = connected over USB). Right-click a device for more commands.
- **Monitor** below the list links the selected device to a monitor, to [several together](#several-monitors-together), or to none.
- **The tabs** below hold the settings of the device (see [Settings](settings.md)).

**Add System** at the bottom of the sidebar shows the systems you do not use yet. Choose one and AmbiBack shows the steps to set it up:

![Setting up a system](../images/system_setup_en.png)

The **status bar** shows how many devices are online and on how many monitors AmbiBack runs.

## Monitors and screen areas

The pages of the systems have one card per connected monitor with a live preview and its state (e.g. "Capturing at 30 fps"). Every card has three buttons:

| Button | Meaning |
| --- | --- |
| **Use** | Turns screen capture on for this monitor. Devices can only start after that. |
| **Start** | Starts the ambient light for all devices linked to this monitor. |
| **Stop** | Stops them. Hue lights are switched off. |

**New lights:** when AmbiBack finds a light it does not know yet, or you add one, it asks once which monitor it should follow and where it stands:

![New light found: choose monitor and place](../images/new_device_en.png)

A single new light already has a suggestion. With several, choose only the lights at your screen. **Not Now** leaves them not assigned. The question appears only while the AmbiBack window is in front, so never over a game. Hue has the assistant [*Choose Lights*](philips-hue.md) instead.

**Linking devices:** open the page of the system, select the device and choose its **Monitor**. Or select it on the [Light page](#light-page) and click the monitor. In *Expert* you can also click the name of a monitor there and tick its devices in the list. A monitor can feed several devices, and a device can follow [several monitors together](#several-monitors-together).

**Choosing screen areas:** select a device on the page of its system. The card of its monitor then shows which parts of the picture it reads:

- **AmbiBack controller:** the number of LEDs *vertical* and *horizontal*, and with the boxes in the corners where the LED strip starts and in which direction it runs (the arrows show the path).
- **Hue light:** twelve sectors along the screen edge (three each on the right, top, left and bottom). Ticked sectors are averaged, so a light to the left of the monitor gets the left sectors. The easiest way is **Place** or the [Choose Lights](philips-hue.md#step-2-choose-lights) assistant.
- **Hue entertainment area:** no sectors; the areas follow the positions of the lights in the area (see [Entertainment areas from the Hue app](philips-hue.md#entertainment-areas-from-the-hue-app)).

### Several monitors together

With more than one monitor, **Monitor** also offers combinations such as *Monitor 1 + 2*:

- **LED strips and Nanoleaf panels** treat the monitors as one large picture, arranged as in the Windows display settings. The strip runs around the outside of all of them; set the LED counts per side for all monitors together.
- **Lamps with one color** show the average of the edges of both monitors, a Hue light that of its sectors on each monitor.

You choose single zones on the [Light page](#light-page), on the frame of the monitors. The same works on the page of the system, in *Expert*, for a lamp with one color (Hue, LIFX, and Govee, Nanoleaf and OpenRGB in a one-color mode): select the lamp and click the fields on the cards, also on several cards. A lamp can follow the left side of monitor 1 and the right side of monitor 2, for example. It shows the average of all ticked fields.

![A lamp with screen areas on two monitors](../images/multi_monitor_en.png)

The device glows while at least one of its monitors runs. For a lamp only that one counts then; a strip stays dark on the side of the stopped monitor.

When a monitor turns off (power saving), AmbiBack pauses and switches Hue lights off.

## Calibration and demo videos

*Tools › Calibration and Demo Videos* opens a YouTube playlist of ambient light test videos. Play one full screen on the monitor to check that the lights show the right colors in the right places.

## Notification area (tray)

The AmbiBack icon in the notification area shows in its tooltip whether and on how many monitors AmbiBack runs. Right-click it for the menu:

![The AmbiBack tray menu](../images/tray_en.png)

The menu offers:

- The status
- **Start All Monitors** / **Stop All Monitors**
- **Show AmbiBack**
- **Exit** (switches Hue lights off first)

If the icon is hidden, click the arrow `^` in the taskbar. To keep it visible, drag it onto the taskbar.
