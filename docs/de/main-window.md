# Das Hauptfenster

[English](../en/main-window.md) · **Deutsch** · [Benutzerhandbuch](../benutzerhandbuch.md)

![Hauptfenster von AmbiBack PC](../images/main_de.png)

Links wählst du, was du einstellen willst: **Licht** für alles gemeinsam oder eines deiner **Systeme** (AmbiBack, Philips Hue, WLED, Govee, OpenRGB, Nanoleaf, LIFX). Die Seite *Licht* zeigt oben deine Monitore, so wie sie in Windows angeordnet sind, darunter die Lampen. Auf der Seite eines Systems stehen die Monitor-Karten in der Mitte und die Einstellungen rechts.

## Toolbar

| Element | Bedeutung |
| --- | --- |
| Statuspunkt und Text | Grün: AmbiBack läuft, mit Anzahl der aktiven Monitore. Grau: gestoppt. |
| **Geräte suchen** | Durchsucht das Netzwerk und die USB-Anschlüsse (`F5`). |
| **Gerät hinzufügen** | Fügt ein Gerät über seine Adresse hinzu. Der Pfeil daneben zeigt die Systeme. |
| **Optionen** | Autostart, Sprache, Protokoll (siehe [Optionen](settings.md#optionen)). |
| **Einfach / Experte** | Wie viel AmbiBack zeigt, siehe [Einfach und Experte](#einfach-und-experte). |
| **Alle starten / Alle stoppen** | Startet oder stoppt das Umgebungslicht auf allen verwendeten Monitoren. |

Weitere Befehle stehen im Menü: *Datei*, *Geräte* (unter anderem Details, WLAN, Offline entfernen und Löschen), *Extras* (Hue Bridge, Kalibrier- und Demovideos), *Ansicht* und *Hilfe*.

## Einfach und Experte

Neue Installationen starten in *Einfach*. Du kannst jederzeit umschalten; dabei geht keine Einstellung verloren, und ausgeblendete Einstellungen wirken weiter.

| | Einfach | Experte |
| --- | --- | --- |
| Seite „Licht“ | Helligkeit, Wirkung, Lampen an und aus mit den Farben, die sie zeigen | zusätzlich Typ, Firmware und Adresse; die Haken ordnen Geräte dem ausgewählten Monitor zu |
| Seite eines Systems | Monitor, Name, Modus, LED-Anordnung; Farben, Glättung und Bildbereich in [Stufen](settings.md#stufen-in-einfach) | Regler mit genauen Werten, zusätzlich Adresse, Bildrate und Verbindung |
| Reiter „Debug“ | – | bei Controllern mit Debug-Unterstützung |

## Die Seite „Licht“

Oben siehst du alle Monitore an ihrem Platz, mit Live-Vorschau. Dahinter leuchtet das Licht deiner Lampen. Das Symbol unter einem Monitor startet oder stoppt ihn.

**So legst du fest, wo eine Lampe steht:**

1. Klicke die Lampe in der Liste an.
2. Klicke im Bild des Monitors auf die Seite, an der sie steht. Die Kästchen dort werden blau.
3. Steht sie an mehreren Stellen, zum Beispiel links und rechts, klicke auch die anderen Seiten an, gern auch an anderen Monitoren. Die Lampe zeigt dann die Mischung. Ein weiterer Klick entfernt eine Seite; ohne Seite ist die Lampe aus.

**Einzelne Zonen:** Jede Seite hat drei Kästchen außen am Rahmen. Blau gefüllt heißt: Die Lampe folgt dieser Zone. Ein Klick füllt oder leert ein Kästchen, so geht zum Beispiel links und dazu *oben links*. Der Mauszeiger zeigt den Namen der Zone, und unter den Monitoren steht in Worten, wo die Lampe jetzt ist.

**Vorschau des Lichts:** Läuft AmbiBack, leuchtet es hinter den Monitoren so, wie das Licht an der Wand aussehen sollte. Bei einer ausgewählten Lampe leuchten genau ihre Zonen in der Farbe, die sie gerade zeigt; eine Lampe mit einer Farbe leuchtet überall gleich, im Mittelwert ihrer Zonen. Bei einem LED-Streifen siehst du die Farben rund um das Bild, ohne Auswahl das Licht aller Lampen zusammen.

LED-Streifen, Controller und Nanoleaf-Panels laufen um ganze Monitore. Klicke die Monitore an, denen sie folgen sollen; mehrere zählen als [ein großes Bild](#mehrere-monitore-zusammen).

**Stimmt die Anordnung nicht?** AmbiBack übernimmt sie aus Windows. **Nummern auf den Monitoren zeigen** blendet auf jedem Monitor kurz seine Nummer ein. **Anordnung in Windows ändern** öffnet die Anzeigeeinstellungen: Ziehe die Monitore dort so, wie sie wirklich stehen, und klicke auf *Übernehmen*. AmbiBack folgt sofort. Beide Links erscheinen bei mehreren Monitoren.

- **Helligkeit** gilt für alle Lampen zusammen: *Dunkel* (25 %), *Mittel* (50 %), *Hell* (75 %) oder *Voll*; in *Experte* ein Regler. *Voll* (100 %) ist die Helligkeit, die für jede Lampe eingestellt ist.
- **Wirkung:** *Ruhig* wechselt die Farben langsam und weich, *Normal* folgt direkt dem Bildschirm, *Lebhaft* macht die Farben kräftiger als auf dem Bildschirm.
- **Lampen:** Der Haken schaltet eine Lampe ein oder aus. Schaltest du sie wieder ein, kehrt sie zu ihrem letzten Monitor zurück; eine Lampe ohne Monitor kommt zum ausgewählten. Das kleine Farbfeld zeigt, was die Lampe gerade zeigt.
- **Monitor und Platz der ausgewählten Lampe:** Dasselbe geht auch über die Felder rechts neben der Liste: welchem Monitor die Lampe folgt und wo sie steht, z. B. *Links*, *Links und rechts*, *Oben*, eine Ecke oder *Rundum*. Bei mehreren Monitoren gilt der Platz für jeden davon. LED-Streifen haben keinen Platz, sondern ihre LED-Anordnung auf der Seite des Systems.

Die Einstellungen einer einzelnen Lampe gelten weiterhin; Helligkeit und Wirkung kommen obendrauf.

## Die Seiten der Systeme

Jedes System hat eine eigene Seite:

![Die Seite eines Systems](../images/system_page_de.png)

- **Oben** stehen die Befehle des Systems: Gerät hinzufügen, Geräte suchen und die Anleitung.
- **Die Liste** zeigt die Geräte dieses Systems mit Monitor und Status (grüner Punkt = online, blauer Punkt = per USB verbunden). Ein Rechtsklick auf ein Gerät zeigt weitere Befehle.
- **Monitor** unter der Liste ordnet das ausgewählte Gerät einem Monitor, [mehreren zusammen](#mehrere-monitore-zusammen) oder keinem zu.
- **Die Reiter** darunter enthalten die Einstellungen des Geräts (siehe [Einstellungen](settings.md)).

**System hinzufügen** unten in der Seitenleiste zeigt die Systeme, die du noch nicht nutzt. Wähle eines, und AmbiBack zeigt die Schritte zum Einrichten:

![Ein System einrichten](../images/system_setup_de.png)

Die **Statusleiste** unten zeigt, wie viele Geräte online sind und auf wie vielen Monitoren AmbiBack läuft.

## Monitore und Bildbereiche

Auf den Seiten der Systeme gibt es für jeden angeschlossenen Monitor eine Karte mit Live-Vorschau und Status (z. B. „Erfasst 30 Bilder/s“). Jede Karte hat drei Schalter:

| Schalter | Bedeutung |
| --- | --- |
| **Verwenden** | Schaltet die Bildschirmerfassung für diesen Monitor ein. Erst dann lassen sich Geräte starten. |
| **Starten** | Startet das Umgebungslicht für alle Geräte, die diesem Monitor zugeordnet sind. |
| **Stoppen** | Stoppt sie wieder. Hue-Lampen gehen dabei aus. |

**Neue Lampen:** Findet AmbiBack eine Lampe, die es noch nicht kennt, oder fügst du eine hinzu, fragt es einmal, welchem Monitor sie folgen soll und wo sie steht:

![Neue Lampe gefunden: Monitor und Platz wählen](../images/new_device_de.png)

Eine einzelne neue Lampe hat schon einen Vorschlag. Bei mehreren wählst du nur die Lampen an deinem Bildschirm aus. Mit **Nicht jetzt** bleiben sie ohne Zuordnung. Die Frage erscheint nur, wenn das Fenster von AmbiBack im Vordergrund ist, also nie über einem Spiel. Für Hue gibt es stattdessen den Assistenten [*Lampen auswählen*](philips-hue.md).

**Geräte zuordnen:** Öffne die Seite des Systems, wähle das Gerät aus und stelle seinen **Monitor** ein. Oder wähle es auf der Seite [„Licht“](#die-seite-licht) aus und klicke den Monitor an. In *Experte* kannst du dort auch den Namen eines Monitors anklicken und in der Liste seine Geräte anhaken. Ein Monitor kann mehrere Geräte bedienen, ein Gerät auch [mehreren Monitoren zusammen](#mehrere-monitore-zusammen) folgen.

**Bildbereiche festlegen:** Wähle ein Gerät auf der Seite seines Systems aus. Die Karte seines Monitors zeigt dann, welche Bildbereiche es auswertet:

- **AmbiBack-Controller:** Anzahl der LEDs *Vertikal* und *Horizontal* sowie über die Kästchen in den Ecken, wo der LED-Streifen beginnt und in welche Richtung er läuft (die Pfeile zeigen den Verlauf).
- **Hue-Lampe:** zwölf Sektoren am Bildrand (je drei rechts, oben, links und unten). Angehakte Sektoren werden gemittelt. Eine Lampe links neben dem Monitor bekommt also die linken Sektoren. Am einfachsten setzt du sie über **Platz** oder über den Assistenten [Lampen auswählen](philips-hue.md#schritt-2-lampen-auswählen).
- **Hue-Entertainment-Bereich:** keine Sektoren; die Bereiche ergeben sich aus den Positionen der Lampen im Bereich (siehe [Entertainment-Bereiche aus der Hue-App](philips-hue.md#entertainment-bereiche-aus-der-hue-app)).

### Mehrere Monitore zusammen

Bei mehreren Monitoren bietet **Monitor** auch Kombinationen an, z. B. *Monitor 1 + 2*:

- **LED-Streifen und Nanoleaf-Panels** behandeln die Monitore wie ein großes Bild, angeordnet wie in den Windows-Anzeigeeinstellungen. Der Streifen läuft außen um alle herum; stelle die LED-Zahlen je Seite für alle Monitore zusammen ein.
- **Lampen mit einer Farbe** zeigen den Mittelwert des Bildrands beider Monitore, eine Hue-Lampe den ihrer Sektoren auf jedem Monitor.

Einzelne Zonen wählst du auf der Seite [„Licht“](#die-seite-licht) am Rahmen der Monitore. Dasselbe geht auf der Seite des Systems in *Experte* für eine Lampe mit einer Farbe (Hue, LIFX, Govee, Nanoleaf und OpenRGB im Einfarb-Modus): Wähle die Lampe aus und klicke auf den Karten die Felder an, auch auf mehreren Karten. So folgt eine Lampe zum Beispiel der linken Seite von Monitor 1 und der rechten Seite von Monitor 2. Die Lampe zeigt den Mittelwert aller angehakten Felder.

![Eine Lampe mit Bildbereichen auf zwei Monitoren](../images/multi_monitor_de.png)

Das Gerät leuchtet, solange mindestens einer seiner Monitore läuft. Bei einer Lampe zählt dann nur dieser; ein Streifen bleibt auf der Seite des gestoppten Monitors dunkel.

Ist ein Monitor aus (Energiesparmodus), pausiert AmbiBack automatisch und schaltet Hue-Lampen aus.

## Kalibrier- und Demovideos

*Extras › Kalibrier- und Demovideos* öffnet eine YouTube-Playlist mit Testvideos für Umgebungslicht. Spiele eines im Vollbild auf dem Monitor ab, um zu prüfen, ob die Lichtquellen die richtigen Farben an den richtigen Stellen zeigen.

## Infobereich (Tray)

Das AmbiBack-Symbol im Infobereich zeigt als Tooltip, ob und auf wie vielen Monitoren AmbiBack läuft. Das Kontextmenü bietet:

- Status
- **Alle Monitore starten** / **Alle Monitore stoppen**
- **AmbiBack anzeigen**
- **Beenden** (schaltet Hue-Lampen vorher aus)

Ist das Symbol versteckt, klicke auf den Pfeil `^` in der Taskleiste. Damit es sichtbar bleibt, ziehe es auf die Taskleiste.
