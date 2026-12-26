# Schnellstart

[English](../en/quick-start.md) · **Deutsch** · [Benutzerhandbuch](../benutzerhandbuch.md)

Vom Download zum Licht an der Wand in wenigen Minuten.

![Hauptfenster von AmbiBack PC](../images/main_de.png)

## 1. Installieren

Lade `AmbiBack-PC-<Version>-setup.exe` von der [Release-Seite](https://github.com/ambiback/ambiback-pc/releases/latest) und starte es. Warnt SmartScreen, klicke auf **Weitere Informationen › Trotzdem ausführen**. Details: [Installation](installation.md).

## 2. Starten und Firewall erlauben

Erlaube AmbiBack beim ersten Start für **private Netzwerke**, wenn die Windows-Firewall fragt. AmbiBack sucht danach selbst nach Geräten.

## 3. Lichtquellen hinzufügen

Klicke links auf **System hinzufügen** und wähle deine Lichtquellen. AmbiBack zeigt die Schritte:

![Ein System einrichten](../images/system_setup_de.png)

- **AmbiBack-Controller (LED-Streifen):** Er erscheint nach der Suche von selbst auf der Seite **AmbiBack** (grüner Punkt = online). Wenn nicht, klicke auf **AmbiBack hinzufügen…** und gib seine IP-Adresse ein. Ein neuer Controller ohne WLAN: per USB anschließen, mit der rechten Maustaste anklicken und **Mit WLAN verbinden…** wählen. Details: [AmbiBack-Geräte](ambiback-devices.md).
- **Philips Hue:** Klicke auf **Bridge, Lampen und Bereiche…**, drücke den Link-Knopf an der Bridge, klicke innerhalb von 30 Sekunden auf **Verbinden**, hake dann unter **Lampen auswählen** deine Lampen und ihre Plätze an und klicke auf **Übernehmen**. Details: [Philips Hue](philips-hue.md).
- **WLED, Govee, OpenRGB, Nanoleaf oder LIFX:** Leuchte vorbereiten (z. B. LAN-Steuerung bei Govee, SDK-Server bei OpenRGB), dann wird sie von selbst gefunden oder über ihre Adresse hinzugefügt; ein Nanoleaf wird mit seinem Ein-/Aus-Knopf gekoppelt. Details: [Netzwerk-Leuchten Schritt für Schritt](network-lights.md).

## 4. Lichtquellen und Monitor verbinden

Bei einer neuen Lampe fragt AmbiBack von selbst, welchem Monitor sie folgen soll. Wähle ihn aus und klicke auf **Übernehmen**. Oder mach es später auf der Seite „Licht“:

1. Klicke links auf **Licht**. Oben stehen deine Monitore, so wie sie in Windows angeordnet sind.
2. Klicke eine Lampe in der Liste an und dann am Monitor auf die Seite, an der sie steht. Bei einem LED-Streifen klickst du den ganzen Monitor an. Bei Hue hat das der Assistent *Lampen auswählen* schon erledigt.

Mehr dazu: [Die Seite „Licht“](main-window.md#die-seite-licht).

## 5. Starten

Klicke in der Toolbar auf **Alle starten** oder auf das Startsymbol unter einem Monitor. Die Lichtquellen folgen jetzt dem Bild.

## 6. Feinabstimmung

- Helligkeit und Wirkung (*Ruhig*, *Normal*, *Lebhaft*) stellst du für alle Lampen auf der [Seite „Licht“](main-window.md#die-seite-licht) ein.
- Bei einem LED-Streifen öffnest du sein System, wählst ihn aus und stellst auf der Monitor-Karte die Anzahl der LEDs und den Anfang des Streifens ein ([Monitore und Bildbereiche](main-window.md#monitore-und-bildbereiche)).
- Du willst mehr einstellen? Auf ihrer Seite hat jede Lampe Stufen für Farben und Glättung; **Experte** hat Regler für genaue Werte ([Einstellungen](settings.md)).
- Unter [Optionen](settings.md#optionen) legst du fest, ob AmbiBack mit Windows startet und sich im Infobereich versteckt.

Klappt etwas nicht? Siehe [Problemlösung](troubleshooting.md).
