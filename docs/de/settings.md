# Einstellungen und Optionen

[English](../en/settings.md) · **Deutsch** · [Benutzerhandbuch](../benutzerhandbuch.md)

## Geräteeinstellungen

Öffne links die Seite eines Systems und wähle ein Gerät aus. Seine Einstellungen stehen unter der Liste und wirken sofort. In *Einfach* klickst du für jede Einstellung eine von wenigen Stufen an, in *Experte* gibt es dafür Regler mit genauen Werten. Helligkeit und Wirkung für alle Lampen findest du auf der [Seite „Licht“](main-window.md#die-seite-licht).

### Stufen in „Einfach“

![Reiter Farben in Einfach: Stufen zum Anklicken](../images/device_levels_de.png)

| Reiter | Einstellung | Stufen | Entspricht in *Experte* |
| --- | --- | --- | --- |
| Farben | Helligkeit | Dunkel, Mittel, Voll | Maximale Helligkeit 40, 70, 100 % |
| Farben | Farbanhebung | Normal, Leicht, Mittel, Stark, Max | Farbverstärkung 0, 15, 30, 50, 75 % |
| Farben | Dunkles aufhellen | Aus, Leicht, Mittel, Stark, Max | Helligkeitsverstärkung 100, 130, 170, 230, 300 % |
| Farben | Restlicht bei Schwarz | Aus, Leicht, Mittel, Stark, Max | Minimale Helligkeit 0, 5, 10, 20, 30 % |
| Farben | Farbton | Warm, Neutral, Kühl | Rot, Grün und Blau zusammen |
| Gerät | Glättung | Aus, Leicht, Mittel, Stark, Max | 0, 100, 250, 500, 800 ms; bei AmbiBack-Controllern 10, 50, 150, 300, 500 ms |
| Gerät | Bildbereich | Schmal, Normal, Breit | Innerer Bildbereich 8, 15, 25 %; bei Controllern 6, 10, 20 %, bei Hue-Bereichen und Nanoleaf 15, 25, 40 % |

Es erscheinen nur Einstellungen, die das Gerät unterstützt. Ist keine Stufe markiert, gilt ein Wert, den du in *Experte* eingestellt hast. Er bleibt, bis du eine Stufe anklickst.

### Reiter „Farben“ in „Experte“

| Regler | Wirkung |
| --- | --- |
| Rot, Grün, Blau | Anteil der jeweiligen Farbe in Prozent, z. B. um einen Farbstich der LEDs oder der Wand auszugleichen. |
| Farbverstärkung | Hebt die vorherrschende Farbe hervor und dämpft die anderen; macht das Licht satter. |
| Helligkeitsverstärkung | Hellt dunkle Bilder auf (über 100 %). |
| Maximale Helligkeit | Obergrenze der Helligkeit. |
| Minimale Helligkeit | Untergrenze, damit es bei dunklen Szenen nicht ganz dunkel wird. |

### Reiter „Gerät“

In *Einfach* hat er Stufen statt Regler; *Bilder pro Sekunde* gibt es nur in *Experte*.

| Einstellung | Wirkung |
| --- | --- |
| Gerätename | Name des Geräts, sofern das Gerät eine Umbenennung unterstützt. |
| Verbindung | *UDP* funktioniert in jedem WLAN und ist Standard; *TCP* braucht ein stabiles WLAN; *USB* für direkt angeschlossene Controller. Bei einer Govee-Leuchte steht hier *Modus*: [Segmente, Einzelfarbe oder zwei Leisten](govee.md#modus-wählen), bei einem OpenRGB-Gerät [Streifen oder eine Farbe](openrgb.md#modus-wählen), bei einem Nanoleaf [Panels nach ihrer Lage oder eine Farbe](nanoleaf.md#modus-wählen), bei einem LIFX-Streifen [Zonen oder eine Farbe](lifx.md#lampen-und-streifen). Andere Netzwerk-Leuchten haben keine Verbindungs-Einstellung. |
| Bilder pro Sekunde | Wie oft Farben gesendet werden. Hue-Streaming: 25 bis 50. WLED/DDP: bis 60. Govee und OpenRGB: standardmäßig 30. Nanoleaf: 20, bis 30. LIFX: 20. |
| Glättung | Übergangszeit zwischen Farben (nicht bei Hue; die Bridge glättet selbst). Bei WLED/DDP, Govee, OpenRGB, Nanoleaf und LIFX glättet AmbiBack PC vor dem Senden (Nanoleaf und LIFX: standardmäßig 100 ms). |
| Innerer Bildbereich (%) | Wie weit die Bildbereiche ins Bild hineinreichen. Bei Hue-Bereichen und Nanoleaf: Größe des Bereichs um jede Lampe bzw. jedes Panel. |

### Reiter „Debug“

In *Experte* erscheint bei Controllern mit Debug-Unterstützung zusätzlich der Reiter **Debug** (Syslog-Ausgabe, Geräteinfo, Neustart).

## Optionen

Klicke in der Toolbar auf **Optionen**.

![Optionen](../images/options_de.png)

| Option | Bedeutung |
| --- | --- |
| Ausgeblendet im Infobereich starten | Das Fenster bleibt beim Start verborgen; AmbiBack läuft im Infobereich. |
| Beim Schließen des Fensters im Infobereich weiterlaufen | Das Schließen-Kreuz blendet das Fenster nur aus. Beenden über *Datei › Beenden* oder das Tray-Menü. |
| AmbiBack mit Windows starten | Trägt diese Kopie von AmbiBack in den Windows-Autostart ein. Die Zeile darunter zeigt, welches Programm Windows derzeit startet. Ist es eine andere Kopie, setze den Haken, um stattdessen diese Kopie zu starten. |
| Sprache | Deutsch, Englisch oder die Windows-Sprache. |
| Govee: API-Schlüssel | Freiwillig: übernimmt die Namen aus der Govee-Home-App und die Segmente von Streifen ([Govee](govee.md#namen-und-segmente-aus-der-govee-app)). **Prüfen** fragt bei Govee nach, ob der Schlüssel gilt. |
| Debug-Protokoll | Schreibt ein Protokoll zur Fehlersuche; leer = Standardpfad. Hue-Schlüssel werden nie protokolliert. |

**Tipp:** Für ein Umgebungslicht, das einfach immer da ist, hake alle drei an: mit Windows starten, ausgeblendet starten, beim Schließen weiterlaufen. Klicke dann einmal auf **Alle starten**; AmbiBack merkt sich, welche Monitore laufen.
