# Govee lights

**English** · [Deutsch](../de/govee.md) · [User guide](../user-guide.md)

> **Testing:** Govee support was built from the published LAN API. The maintainer has tested it with a Govee H619A strip in *Segments* mode; other models were tested against a simulated light only. The *Segments* mode uses an undocumented protocol. If you own a Govee light, please [report which model works in which mode](network-lights.md#report-a-test). Testers for models other than the H619A are collected in [issue #67](https://github.com/ambiback/ambiback-pc/issues/67). Step by step for all network lights: [Network lights step by step](network-lights.md).

AmbiBack PC can drive Govee Wi-Fi lights (LED strips, light bars, TV backlights, floor lamps) over the **Govee LAN API**, directly on your network, without the Govee cloud and without an account. Only if you want the names from the Govee app (see below), AmbiBack PC asks the Govee cloud for them with your API key.

## Suitable models

The best lights for AmbiBack PC are those that show several colors at once in [*Segments*](#choose-the-mode) mode. These models are on Govee's [list of devices with LAN Control](https://app-h5.govee.com/user-manual/wlan-guide) and are marked in [Govee's product data](https://github.com/fu-raz/signalrgb-govee-direct-connect) (as of September 2025) for the protocol behind the *Segments* mode:

> **Only the H619A has been tested so far.** For the other models this data suggests that the *Segments* mode works, but nobody has checked it.

### Tested

| Picture | Model | Light | Amazon.de |
| --- | --- | --- | --- |
| <img src="../images/govee_model_h619.jpg" alt="RGBIC Pro LED strip, 5 m" width="120"> | H619A | RGBIC Pro LED strip, 5 m | [View](https://www.amazon.de/dp/B09BN2PSR8?tag=ambiback-21) |

### For TV and monitor

Strips and light bars for the back of the screen or beside it. H619C and H619E are longer versions of the tested H619A.

| Picture | Model | Light | Amazon.de |
| --- | --- | --- | --- |
| <img src="../images/govee_model_h619.jpg" alt="RGBIC Pro LED strip, 10 m" width="120"> | H619C | RGBIC Pro LED strip, 10 m | [View](https://www.amazon.de/dp/B09BN52W57?tag=ambiback-21) |
| <img src="../images/govee_model_h619.jpg" alt="RGBIC Pro LED strip, 2 × 10 m" width="120"> | H619E | RGBIC Pro LED strip, 2 × 10 m | [View](https://www.amazon.de/dp/B0BV6Q5X4G?tag=ambiback-21) |
| <img src="../images/govee_model_h6047.jpg" alt="RGBIC gaming light bars with smart controller" width="120"> | H6047 | RGBIC gaming light bars with smart controller | [View](https://www.amazon.de/dp/B0BD7MBKG4?tag=ambiback-21) |
| <img src="../images/govee_model_h61f5.jpg" alt="Strip Light 2 Pro, 5 m" width="120"> | H61F5 | Strip Light 2 Pro, 5 m | [View](https://www.amazon.de/dp/B0DB1BJHJ9?tag=ambiback-21) |
| <img src="../images/govee_model_h61d.jpg" alt="Neon Rope Light 2, 3 m" width="120"> | H61D3 | Neon Rope Light 2, 3 m | [View](https://www.amazon.de/dp/B0GS5M65TY?tag=ambiback-21) |
| <img src="../images/govee_model_h61d.jpg" alt="Neon Rope Light 2, 5 m" width="120"> | H61D5 | Neon Rope Light 2, 5 m | [View](https://www.amazon.de/dp/B0CQRBC3Y2?tag=ambiback-21) |
| <img src="../images/govee_model_h61c3.jpg" alt="RGBIC neon rope light for desks, 3 m" width="120"> | H61C3 | RGBIC neon rope light for desks, 3 m | [View](https://www.amazon.de/dp/B0BXW6P739?tag=ambiback-21) |
| <img src="../images/govee_model_h61b.jpg" alt="RGBIC LED strip with cover, 3 m" width="120"> | H61B3 | RGBIC LED strip with cover, 3 m | [View](https://www.amazon.de/dp/B0D5R7KDM1?tag=ambiback-21) |
| <img src="../images/govee_model_h61b.jpg" alt="RGBIC LED strip with cover, 10 m" width="120"> | H61B6 | RGBIC LED strip with cover, 10 m | [View](https://www.amazon.de/dp/B0D5R5638S?tag=ambiback-21) |

### Room light

Lamps that carry the screen colors into the room.

| Picture | Model | Light | Amazon.de |
| --- | --- | --- | --- |
| <img src="../images/govee_model_h60b0.jpg" alt="Uplighter floor lamp" width="120"> | H60B0 | Uplighter floor lamp | [View](https://www.amazon.de/dp/B0F1CS4VC2?tag=ambiback-21) |
| <img src="../images/govee_model_h6022.jpg" alt="Table Lamp 2" width="120"> | H6022 | Table Lamp 2 | [View](https://www.amazon.de/dp/B0D87LPS7T?tag=ambiback-21) |
| <img src="../images/govee_model_h6020.jpg" alt="Table Lamp 2 Pro x Sound by JBL" width="120"> | H6020 | Table Lamp 2 Pro x Sound by JBL | [View](https://www.amazon.de/dp/B0F3DC8393?tag=ambiback-21) |
| <img src="../images/govee_model_h60a4.jpg" alt="Square ceiling light, 30 cm" width="120"> | H60A4 | Square ceiling light, 30 cm | [View](https://www.amazon.de/dp/B0DZ6MYTZX?tag=ambiback-21) |

### Outdoor

For patio and garden, for example for a movie night outside.

| Picture | Model | Light | Amazon.de |
| --- | --- | --- | --- |
| <img src="../images/govee_model_h7025.jpg" alt="Outdoor clear bulb string lights, 15 m" width="120"> | H7025 | Outdoor clear bulb string lights, 15 m | [View](https://www.amazon.de/dp/B0DXVLVF4F?tag=ambiback-21) |
| <img src="../images/govee_model_h7093.jpg" alt="Outdoor Spotlights 2, 2-pack" width="120"> | H7093 | Outdoor Spotlights 2, 2-pack | [View](https://www.amazon.de/dp/B0DXZW298N?tag=ambiback-21) |
| <img src="../images/govee_model_h7094.jpg" alt="Outdoor Spotlights 2, 4-pack" width="120"> | H7094 | Outdoor Spotlights 2, 4-pack | [View](https://www.amazon.de/dp/B0DXZWNF4J?tag=ambiback-21) |
| <img src="../images/govee_model_h7057.jpg" alt="Outdoor Flood Lights 2, 4-pack" width="120"> | H7057 | Outdoor Flood Lights 2, 4-pack | [View](https://www.amazon.de/dp/B0DG2RFDH7?tag=ambiback-21) |
| <img src="../images/govee_model_h7076.jpg" alt="Outdoor UpDown wall light" width="120"> | H7076 | Outdoor UpDown wall light | [View](https://www.amazon.de/dp/B0F8B32Q5F?tag=ambiback-21) |

Compare the model number in the product details before you buy: lights with almost the same name can differ. The list is not complete; other models with LAN Control work at least in *Single color* mode.

*The pictures were generated with AI from Govee's product photos and show the type of light; details and length can differ.*

*The Amazon links are affiliate links. As an Amazon Associate I earn from qualifying purchases.*

## Before you start: switch on LAN Control

The LAN API is off by default. Without it AmbiBack PC cannot find or control the light.

1. In the **Govee Home** app open the light and tap the gear icon at the top right (**Device settings**).
2. Further down, under *Other*, switch on **LAN Control**.
3. The app shows a note: with LAN Control the light can no longer be a *Distributed Gateway*, a sensor bound to it may work less well, and the light uses a little more power in standby. Tap **Confirm**.

Not every model offers LAN Control; Govee lists the models in its [LAN API guide](https://app-h5.govee.com/user-manual/wlan-guide). If a listed model has no switch, unplug the light for a moment and look again after about 30 minutes. If it cannot be switched on and the app asks for a firmware update first, do the update: it is in the device settings next to the firmware version and needs Bluetooth, so keep the phone close to the light.

The PC and the light must be on the same network.

## Add a Govee light

**Found on their own:** **Find Devices** (`F5`) also looks for Govee lights with LAN Control. Every light that answers appears in the list as *Govee (LAN)*, named after its model (e.g. *Govee H6199*).

**By hand:** click **Add**, enter the IP address of the light and choose **Govee (LAN)** as device type, or leave *Detect the device type automatically* ticked. You find the address in your router.

A light found again under a new address keeps its settings (it is recognized by its device ID).

## Names and segments from the Govee app

The LAN API reports only the model, so a new light is called e.g. *Govee H619A*. With a **Govee API key** AmbiBack PC also takes the **name you gave the light in the Govee Home app** and, for strips, the **number of segments**. Optional: without a key nothing is sent to Govee.

1. **Apply for a key:** in the Govee Home app open your profile (bottom right), tap the gear icon at the top (**Settings**) and choose **Apply for API Key**. Enter a **name** and a **reason** (e.g. "AmbiBack PC: names of my lights"), tick the **terms of service** and tap **Submit**. Govee sends the key to the e-mail address of your Govee account. Each account has one valid key; applying again replaces the old one. Govee gives the key for free and only for non-commercial use: using it for your own lights is fine. The pictures of the steps are in the [German guide](../de/govee.md#namen-und-segmente-aus-der-govee-app).
2. **Enter it:** in AmbiBack PC click **Options** in the toolbar, paste the key into **API key** on the **Govee** card and click **Check**. It shows how many devices your Govee account has. Click **OK**.
3. AmbiBack PC takes the names and segments at once, and again on every **Find Devices** (`F5`).

![Govee light with the name from the Govee app](../images/govee_cloud_name_en.png)

What is taken:

- **Name:** as long as the light still has the name AmbiBack PC gave it (the model, or the name from the Govee app). A name you give the light in AmbiBack PC is kept; renaming it in the Govee app later changes nothing then.
- **Segments:** stored as the light's LED count. The layout on the monitor card follows it while you have not changed the layout yourself; otherwise use **Layout from LED Count** in the menu of the light.

The key is stored encrypted for your Windows user (DPAPI). The request goes to `openapi.api.govee.com`; the colors always go over the local network. Without internet access the lights keep working, only the names are not updated. To stop it, clear the key in the options.

## Choose the mode

Select the light and open the **Device** tab. The *Mode* setting replaces the connection setting there:

![Govee light with the Mode setting on the Device tab](../images/govee_device_en.png)


| Mode | What it does |
| --- | --- |
| **Segments (DreamView)** | Default. Sends one color per LED of the layout; the light spreads them over its segments. This uses the protocol behind Govee's DreamView and Razer Chroma support, which is not documented by Govee and works only on models with DreamView. |
| **Single color (any model)** | Sends the average color of the screen as one color, at most 10 times per second. Works on every light with LAN Control. |

If the light stays on its own scene in *Segments* mode, the model probably has no DreamView: switch to *Single color*.

## Set up the layout

In *Segments* mode the layout works like for an [AmbiBack controller](ambiback-devices.md#set-up-the-led-layout):

1. Click **Use** on the monitor card and tick the Govee light in the device list.
2. Select the light. On the monitor card set the number of LEDs **vertical** (one side) and **horizontal** (top or bottom), and the start corner and direction.
3. Click **Start**.

A new Govee light starts with 5 horizontal and 3 vertical (16 colors in total). Over the LAN Govee does not report how many segments a light has. With an [API key](#names-and-segments-from-the-govee-app) AmbiBack PC takes the number from the Govee cloud; otherwise set the counts so that the total matches the segments of your light, or the number the Govee app shows for DreamView. At most 255 colors are sent.

## Settings

All sliders on the [*Colors* and *Device* tabs](settings.md) work for Govee:

- **Frames per second**: 30 by default. In *Single color* mode at most 10 colors per second are sent anyway.
- **Smoothing**: 0 (off) by default. Higher values fade the colors more softly; AmbiBack PC does this before sending.
- **Red, Green, Blue**, **Color boost**, **Value gain**, **Maximum brightness** and **Minimum brightness** are applied in AmbiBack PC. While streaming AmbiBack PC sets the light to full brightness, so that only these sliders count (see below).

## Start and stop

On start AmbiBack PC asks the light how it is set (on or off, brightness, color), switches it on and sets it to full brightness. When AmbiBack stops, the monitor turns off or the PC goes to sleep, the light goes back to that state:

- **Brightness** as before.
- **If it was off**, it is switched off again.
- **Color:** in *Segments* mode the light returns to the scene or color set in the Govee app. In *Single color* mode it gets its previous color; a scene (e.g. an effect from the Govee app) cannot be restored over the LAN.

If the light does not answer the query at the start, AmbiBack PC leaves its brightness alone and leaves it on after the stop.

Only one program can drive the light at a time: close DreamView in the Govee app and other tools that control the light over the LAN.

## Check without a monitor

From a command line you can stream a moving test picture to a light:

```powershell
& "$env:LOCALAPPDATA\Programs\AmbiBack\AmbiBack.exe" --govee-test 192.168.0.43 10
```

Add `single` at the end for *Single color* mode. It reports what the light answers about itself (model, device ID, firmware) and the frames per second it sends. Stop the monitor that drives this light first, so that only one sends.

## Problems

| Problem | Solution |
| --- | --- |
| The light is not found | Is *LAN Control* switched on in the Govee Home app? Is the light on the same network? Some routers block multicast between Wi-Fi and LAN; **Add** it by IP address. A firewall must let UDP port 4002 in. |
| The light stays on its own scene | In *Segments* mode: the model may not support DreamView, switch to *Single color*. Close DreamView in the Govee app. |
| Colors on the wrong side | Change the start corner or direction on the monitor card. Check the counts per side against the segments of the light. |
| The light stays on or brighter than before after the stop | It did not answer the query at the start (the answer comes in on UDP port 4002, which a firewall must let in). |
| The colors change slowly | In *Single color* mode the light gets at most 10 colors per second. Use *Segments* if the model supports it. |
