# Govee-Leuchten

[English](../en/govee.md) · **Deutsch** · [Benutzerhandbuch](../benutzerhandbuch.md)

> **Tests:** Die Govee-Unterstützung ist nach der veröffentlichten LAN-API entstanden. Der Entwickler hat sie mit einem Govee-H619A-Streifen im Modus *Segmente* getestet; andere Modelle nur gegen eine nachgebaute Leuchte. Der Modus *Segmente* nutzt ein nicht dokumentiertes Protokoll. Wenn du eine Govee-Leuchte hast, [melde bitte, welches Modell in welchem Modus klappt](network-lights.md#test-melden). Tester für andere Modelle als den H619A sammelt [Issue #67](https://github.com/ambiback/ambiback-pc/issues/67). Schritt für Schritt für alle Netzwerk-Leuchten: [Netzwerk-Leuchten Schritt für Schritt](network-lights.md).

AmbiBack PC kann Govee-WLAN-Leuchten (LED-Streifen, Lichtleisten, TV-Hintergrundbeleuchtungen, Stehlampen) über die **Govee-LAN-API** ansteuern: direkt im Netzwerk, ohne Govee-Cloud und ohne Konto. Nur wenn du die Namen aus der Govee-App übernehmen willst (siehe unten), fragt AmbiBack PC sie mit deinem API-Schlüssel in der Govee-Cloud ab.

## Passende Modelle

Für AmbiBack PC eignen sich am besten Leuchten, die im Modus [*Segmente*](#modus-wählen) mehrere Farben zugleich zeigen. Diese Modelle stehen auf Govees [Liste der Geräte mit LAN-Steuerung](https://app-h5.govee.com/user-manual/wlan-guide) und sind in [Govees Produktdaten](https://github.com/fu-raz/signalrgb-govee-direct-connect) (Stand September 2025) für das Protokoll hinter dem Modus *Segmente* gekennzeichnet:

> **Getestet ist davon bisher nur der H619A.** Bei den anderen Modellen ist der Modus *Segmente* nach diesen Daten zu erwarten, aber nicht geprüft.

### Getestet

| Modell | Leuchte | Daten | Amazon.de |
| --- | --- | --- | --- |
| H619A | RGBIC-Pro-LED-Streifen, 5 m | 130 lm/m · 20 Segmente mit je 6 LEDs (von einem Nutzer gemessen) · 24 W | Anzeige: [Ansehen](https://www.amazon.de/dp/B09BN2PSR8?tag=ambiback-21) |

### Für Fernseher und Monitor

Streifen und Lichtleisten für die Rückseite oder neben dem Bildschirm. H619C und H619E sind längere Ausführungen des getesteten H619A.

| Modell | Leuchte | Daten | Amazon.de |
| --- | --- | --- | --- |
| H619C | RGBIC-Pro-LED-Streifen, 10 m | – | Anzeige: [Ansehen](https://www.amazon.de/dp/B09BN52W57?tag=ambiback-21) |
| H619E | RGBIC-Pro-LED-Streifen, 2 × 10 m | – | Anzeige: [Ansehen](https://www.amazon.de/dp/B0BV6Q5X4G?tag=ambiback-21) |
| H6056 | Flow Plus Lichtleisten | 2 Leisten · 12 Segmente\* | – |
| H6047 | RGBIC-Gaming-Lichtleisten mit Smart Controller | 2 Leisten · 10 Segmente\* | Anzeige: [Ansehen](https://www.amazon.de/dp/B0BD7MBKG4?tag=ambiback-21) |
| H61F5 | Lichtstreifen 2 Pro, 5 m | 340 lm/m · 60 LEDs/m · 10 Segmente/m | Anzeige: [Ansehen](https://www.amazon.de/dp/B0DB1BJHJ9?tag=ambiback-21) |
| H61D3 | Neonlichtschlauch 2, 3 m | 15 Segmente\* | Anzeige: [Ansehen](https://www.amazon.de/dp/B0GS5M65TY?tag=ambiback-21) |
| H61D5 | Neonlichtschlauch 2, 5 m | 48 W | Anzeige: [Ansehen](https://www.amazon.de/dp/B0CQRBC3Y2?tag=ambiback-21) |
| H61C3 | RGBIC-Neonlichtschlauch für Schreibtische, 3 m | 84 LEDs/m · 42 Segmente · 36 W | Anzeige: [Ansehen](https://www.amazon.de/dp/B0BXW6P739?tag=ambiback-21) |
| H61B3 | RGBIC-LED-Streifen mit Abdeckung, 3 m | 60 LEDs/m · bis 50 Segmente (Angabe für die Baureihe) | Anzeige: [Ansehen](https://www.amazon.de/dp/B0D5R7KDM1?tag=ambiback-21) |
| H61B6 | RGBIC-LED-Streifen mit Abdeckung, 10 m | 60 LEDs/m · bis 50 Segmente (Angabe für die Baureihe) | Anzeige: [Ansehen](https://www.amazon.de/dp/B0D5R5638S?tag=ambiback-21) |

### Raumlicht

Lampen, die die Bildschirmfarben im Raum fortsetzen.

| Modell | Leuchte | Daten | Amazon.de |
| --- | --- | --- | --- |
| H60B0 | Uplighter-Stehlampe | 1.000 lm · 3 Zonen (oben, Mitte, unten) · 24 W | Anzeige: [Ansehen](https://www.amazon.de/dp/B0F1CS4VC2?tag=ambiback-21) |
| H6022 | Tischlampe 2 | 500 lm | Anzeige: [Ansehen](https://www.amazon.de/dp/B0D87LPS7T?tag=ambiback-21) |
| H6020 | Tischlampe 2 Pro x Sound by JBL | 210 LEDs · 15 Segmente\* | Anzeige: [Ansehen](https://www.amazon.de/dp/B0F3DC8393?tag=ambiback-21) |
| H60A4 | Quadratische Deckenleuchte, 30 cm | 2.400 lm · 11 Segmente\* · 24 W | Anzeige: [Ansehen](https://www.amazon.de/dp/B0DZ6MYTZX?tag=ambiback-21) |

### Außen

Für Terrasse und Garten, zum Beispiel beim Filmabend im Freien.

| Modell | Leuchte | Daten | Amazon.de |
| --- | --- | --- | --- |
| H7025 | Outdoor-Lichterkette mit klaren Lampen, 15 m | 80 lm je Lampe · 15 Lampen, einzeln steuerbar · 24 W · IP67 | Anzeige: [Ansehen](https://www.amazon.de/dp/B0DXVLVF4F?tag=ambiback-21) |
| H7093 | Außenstrahler 2, 2er-Pack | 700 lm je Strahler · 2 Strahler · IP67 | Anzeige: [Ansehen](https://www.amazon.de/dp/B0DXZW298N?tag=ambiback-21) |
| H7094 | Außenstrahler 2, 4er-Pack | 700 lm je Strahler · 4 Strahler · 24 W · IP67 | Anzeige: [Ansehen](https://www.amazon.de/dp/B0DXZWNF4J?tag=ambiback-21) |
| H7057 | Außenflutlichter 2, 4er-Pack | 4.000 lm zusammen · 4 Strahler · 85 W · IP66 | Anzeige: [Ansehen](https://www.amazon.de/dp/B0DG2RFDH7?tag=ambiback-21) |
| H7076 | Outdoor-UpDown-Wandleuchte | 1.400 lm · 15 Segmente\* · 24 W · IP66 | Anzeige: [Ansehen](https://www.amazon.de/dp/B0F8B32Q5F?tag=ambiback-21) |

**Zu den Daten:** Sie stammen von den Produktseiten von Govee (Stand Dezember 2026); wo eine Angabe fehlt, nennt Govee sie nicht oder die Quellen widersprechen sich. Mit \* markierte Segmentzahlen haben Nutzer gemeldet, meist aus der Govee-App. Wie viele Segmente im Modus *Segmente* einzeln leuchten, kann davon abweichen. Bei H7076 sagt Govee nicht, ob die Lumen je Leuchte oder für das Set gelten.

Vergleiche vor dem Kauf die Modellnummer in den Produktdetails: Fast gleich benannte Leuchten können sich unterscheiden. Die Liste ist nicht vollständig; andere Modelle mit LAN-Steuerung klappen mindestens im Modus *Einzelfarbe*.

*Die Amazon-Links sind Partnerlinks. Als Amazon-Partner verdiene ich an qualifizierten Verkäufen.*

## Vorher: LAN-Steuerung einschalten

Die LAN-API ist ab Werk aus. Ohne diese Einstellung kann AmbiBack PC die Leuchte weder finden noch steuern.

1. Öffne in der **Govee-Home**-App die Leuchte und tippe oben rechts auf das Zahnrad (**Geräteeinstellungen**).
2. Schalte unten unter *Andere* **LAN Steuerung** ein.

   ![Schalter LAN Steuerung in den Geräteeinstellungen der Govee-Home-App](../images/govee_lan_control_de.png)

3. Die App zeigt einen Hinweis: Mit LAN-Steuerung kann die Leuchte kein *verteiltes Gateway* (*Distributed Gateway*) mehr sein, ein daran gebundener Sensor arbeitet dann eventuell schlechter, und die Leuchte braucht im Standby etwas mehr Strom. Tippe auf **Bestätigen**.

   ![Hinweis der Govee-Home-App beim Einschalten der LAN-Steuerung](../images/govee_lan_control_tip_de.png)

Nicht jedes Modell bietet LAN-Steuerung an; Govee führt die Modelle in seiner [Anleitung zur LAN-API](https://app-h5.govee.com/user-manual/wlan-guide) auf (englisch). Fehlt der Schalter bei einem Modell aus der Liste, nimm die Leuchte kurz vom Strom und schau nach etwa 30 Minuten wieder nach. Lässt sie sich nicht einschalten und verlangt die App vorher ein Firmware-Update, mach zuerst das Update: Es steht in den Geräteeinstellungen bei der Firmware-Version und braucht Bluetooth, das Handy also in der Nähe der Leuchte.

PC und Leuchte müssen im selben Netz sein.

## Govee-Leuchte hinzufügen

**Automatisch:** **Geräte suchen** (`F5`) sucht auch nach Govee-Leuchten mit LAN-Steuerung. Jede Leuchte, die antwortet, erscheint auf der Seite **Govee**, benannt nach ihrem Modell (z. B. *Govee H6199*).

**Von Hand:** Klicke auf der Seite Govee auf **Govee hinzufügen…** (**System hinzufügen › Govee**, wenn es sie noch nicht gibt) und gib die IP-Adresse der Leuchte ein. Die Adresse findest du in deinem Router.

Eine Leuchte, die unter einer neuen Adresse wieder gefunden wird, behält ihre Einstellungen (sie wird an ihrer Geräte-ID erkannt).

## Namen und Segmente aus der Govee-App

Die LAN-API meldet nur das Modell, deshalb heißt eine neue Leuchte z. B. *Govee H619A*. Mit einem **Govee-API-Schlüssel** übernimmt AmbiBack PC auch den **Namen, den du der Leuchte in der Govee-Home-App gegeben hast**, und bei Streifen die **Zahl der Segmente**. Das ist freiwillig: Ohne Schlüssel wird nichts an Govee geschickt.

1. **Schlüssel beantragen:** Öffne in der Govee-Home-App dein Profil (unten rechts), tippe oben auf das Zahnrad (**Einstellungen**) und wähle **API-Schlüssel beantragen**.

   ![Eintrag API-Schlüssel beantragen in den Einstellungen der Govee-Home-App](../images/govee_api_key_menu_de.png)

   Trage einen **Namen** und einen **Grund für den Antrag** ein (z. B. „AmbiBack PC: Namen meiner Leuchten“), hake die **Servicebedingungen** an und tippe auf **Senden**.

   ![Antrag auf einen API-Schlüssel in der Govee-Home-App](../images/govee_api_key_form_de.png)

   Govee schickt den Schlüssel an die E-Mail-Adresse deines Govee-Kontos. Pro Konto gilt ein Schlüssel; ein neuer Antrag ersetzt den alten. Govee gibt den Schlüssel kostenlos und nur für nicht kommerzielle Zwecke aus: für deine eigenen Leuchten passt das.

   ![Bestätigung des Antrags in der Govee-Home-App](../images/govee_api_key_sent_de.png)
2. **Eintragen:** Klicke in AmbiBack PC in der Symbolleiste auf **Optionen**, füge den Schlüssel auf der Karte **Govee** bei **API-Schlüssel** ein und klicke auf **Prüfen**. Es zeigt, wie viele Geräte dein Govee-Konto hat. Klicke auf **OK**. In *Experte* führt auch der Knopf **Govee-API-Schlüssel…** auf der Seite Govee dorthin.
3. AmbiBack PC übernimmt Namen und Segmente sofort und bei jedem **Geräte suchen** (`F5`) erneut.

![Govee-Leuchte mit dem Namen aus der Govee-App](../images/govee_cloud_name_de.png)

Was übernommen wird:

- **Name:** solange die Leuchte noch den Namen hat, den AmbiBack PC ihr gegeben hat (das Modell oder den Namen aus der Govee-App). Ein Name, den du der Leuchte in AmbiBack PC gibst, bleibt; ein späteres Umbenennen in der Govee-App ändert dann nichts.
- **Segmente:** werden als LED-Zahl der Leuchte gespeichert, außer bei Modellen, deren Zahl AmbiBack PC schon kennt: Die Cloud nennt manchmal mehr Segmente, als es gibt. Die Anordnung auf der Monitor-Karte folgt ihr, solange du sie nicht selbst geändert hast; sonst im Menü der Leuchte **Layout aus LED-Anzahl** wählen.

Der Schlüssel wird für deinen Windows-Benutzer verschlüsselt gespeichert (DPAPI). Die Anfrage geht an `openapi.api.govee.com`; die Farben gehen immer über das lokale Netz. Ohne Internet funktionieren die Leuchten weiter, nur die Namen werden nicht aktualisiert. Zum Abschalten den Schlüssel in den Optionen löschen.

## Modus wählen

Wähle die Leuchte auf der Seite Govee aus. *Modus* steht auf dem Reiter **Gerät** (das Bild zeigt *Experte*):

![Govee-Leuchte mit der Einstellung Modus auf dem Reiter Gerät](../images/govee_device_de.png)


| Modus | Was er macht |
| --- | --- |
| **Segmente (DreamView)** | Standard. Sendet eine Farbe je LED der Anordnung; die Leuchte verteilt sie auf ihre Segmente. Das nutzt das Protokoll hinter Govees DreamView- und Razer-Chroma-Unterstützung, das Govee nicht dokumentiert, und klappt nur bei Modellen mit DreamView. |
| **Einzelfarbe (jedes Modell)** | Sendet die Durchschnittsfarbe des Bildschirms als eine Farbe, höchstens 10-mal pro Sekunde. Klappt bei jeder Leuchte mit LAN-Steuerung. |
| **Zwei Leisten (links und rechts)** | Für Modelle aus zwei Lichtleisten, die sich als *ein* Gerät melden. Die eine Leiste folgt dem linken Bildrand, die andere dem rechten. Nutzt dasselbe Protokoll wie *Segmente*. H6056 und H6047 beginnen in diesem Modus. |

Bleibt die Leuchte im Modus *Segmente* bei ihrer eigenen Szene, hat das Modell vermutlich kein DreamView: Wechsle zu *Einzelfarbe*.

## Anordnung einstellen

Im Modus *Segmente* funktioniert die Anordnung wie bei einem [AmbiBack-Controller](ambiback-devices.md#led-anordnung-einstellen):

1. Klicke auf der Monitor-Karte auf **Verwenden**. Wähle auf der Seite **Govee** die Leuchte aus und stelle bei **Monitor** den Monitor ein.
2. Stelle auf der Monitor-Karte die Zahl der LEDs **vertikal** (eine Seite) und **horizontal** (oben oder unten) ein, dazu Startecke und Richtung.
3. Klicke auf **Starten**.

Eine neue Govee-Leuchte beginnt mit 5 horizontal und 3 vertikal (zusammen 16 Farben). Über das LAN meldet Govee nicht, wie viele Segmente eine Leuchte hat. Bei Modellen, deren Segmentzahl in der [Liste oben](#passende-modelle) steht, füllt AmbiBack PC die Zahlen selbst aus, solange du die Anordnung nicht geändert hast. Für andere Modelle gilt: Mit einem [API-Schlüssel](#namen-und-segmente-aus-der-govee-app) übernimmt AmbiBack PC die Zahl aus der Govee-Cloud; sonst stelle die Zahlen so ein, dass die Summe zu den Segmenten deiner Leuchte passt, oder zu der Zahl, die die Govee-App für DreamView zeigt. Gesendet werden höchstens 255 Farben.

## Zwei Leisten einstellen

Im Modus *Zwei Leisten* gibt es keine LED-Zahlen auf der Monitor-Karte. Stelle die Leisten links und rechts neben den Monitor und klicke auf dem Reiter **Gerät** auf **Testlicht zeigen**. 15 Sekunden lang muss die linke Leiste blau leuchten, die rechte orange und beide oben weiß. Ändere, was nicht stimmt; das Testlicht zeigt es sofort. Danach ist die Leuchte wieder wie vorher.

![Einstellungen für zwei Govee-Leisten, daneben die Monitor-Karte mit einem Pfeil je Leiste](../images/govee_bars_de.png)

| Einstellung | Wann du sie brauchst |
| --- | --- |
| **Links und rechts vertauscht** | Die linke Leiste leuchtet orange, die rechte blau. |
| **Steht auf dem Kopf** (je Leiste) | Die Leiste ist unten weiß statt oben. |
| **Segmente je Leiste** | Eine Leiste zeigt beide Farben: Dann stimmt die Zahl nicht. Vorgabe: 6 beim H6056, 5 beim H6047, nach Angaben von Nutzern. *Einfach* zeigt die Einstellung nur, wenn die Zahl von der Vorgabe abweicht oder das Modell unbekannt ist. |

Die Pfeile auf der Monitor-Karte zeigen, wo jede Leiste beginnt. Ein H6056 aus einer älteren Version von AmbiBack PC wechselt beim ersten Start von selbst in diesen Modus. Steht er auf *Einzelfarbe* oder hast du seine LED-Anordnung selbst geändert, bleibt alles, wie es ist; wähle dann den Modus selbst.

> **Noch nicht mit echten Leisten bestätigt.** Wenn du welche hast, schreib bitte in [Issue #67](https://github.com/ambiback/ambiback-pc/issues/67), ob Segmentzahl und Seiten stimmen.

## Einstellungen

In *Experte* wirken alle Regler auf den Reitern [„Farben“ und „Gerät“](settings.md) auch für Govee:

- **Bilder pro Sekunde**: standardmäßig 30. Im Modus *Einzelfarbe* werden ohnehin höchstens 10 Farben pro Sekunde gesendet.
- **Glättung**: standardmäßig 0 (aus). Höhere Werte blenden die Farben weicher über; AmbiBack PC erledigt das vor dem Senden.
- **Rot, Grün, Blau**, **Farbverstärkung**, **Helligkeitsverstärkung**, **Maximale Helligkeit** und **Minimale Helligkeit** wendet AmbiBack PC an. Während des Streamens stellt AmbiBack PC die Leuchte auf volle Helligkeit, damit nur diese Regler gelten (siehe unten).

## Starten und Stoppen

Beim Start fragt AmbiBack PC die Leuchte, wie sie gerade eingestellt ist (an oder aus, Helligkeit, Farbe), schaltet sie ein und stellt sie auf volle Helligkeit. Stoppt AmbiBack, geht der Monitor aus oder schläft der PC, kommt die Leuchte wieder in diesen Zustand:

- **Helligkeit** wie vorher.
- **War sie aus**, geht sie wieder aus.
- **Farbe:** In den Modi *Segmente* und *Zwei Leisten* kehrt die Leuchte zur Szene oder Farbe aus der Govee-App zurück. Im Modus *Einzelfarbe* bekommt sie die Farbe von vorher; eine Szene (z. B. ein Effekt aus der Govee-App) lässt sich über das LAN nicht wiederherstellen.

Antwortet die Leuchte beim Start nicht auf die Abfrage, ändert AmbiBack PC ihre Helligkeit nicht und lässt sie nach dem Stoppen an.

Es kann immer nur ein Programm die Leuchte steuern: Beende DreamView in der Govee-App und andere Programme, die die Leuchte über das LAN steuern.

## Ohne Monitor prüfen

Über die Kommandozeile kannst du ein bewegtes Testbild an eine Leuchte streamen:

```powershell
& "$env:LOCALAPPDATA\Programs\AmbiBack\AmbiBack.exe" --govee-test 192.168.0.43 10
```

Mit `single` am Ende im Modus *Einzelfarbe*. Es zeigt, was die Leuchte über sich meldet (Modell, Geräte-ID, Firmware), und wie viele Bilder pro Sekunde gesendet werden. Stoppe vorher den Monitor, der diese Leuchte ansteuert, damit nur einer sendet.

## Probleme

| Problem | Lösung |
| --- | --- |
| Die Leuchte wird nicht gefunden | Ist *LAN-Steuerung* in der Govee-Home-App eingeschaltet? Ist die Leuchte im selben Netz? Manche Router sperren Multicast zwischen WLAN und LAN; **Hinzufügen** mit IP-Adresse. Eine Firewall muss UDP-Port 4002 hereinlassen. |
| Die Leuchte bleibt bei ihrer eigenen Szene | Im Modus *Segmente*: Das Modell unterstützt DreamView eventuell nicht, wechsle zu *Einzelfarbe*. Beende DreamView in der Govee-App. |
| Farben auf der falschen Seite | Bei zwei Leisten: [Zwei Leisten einstellen](#zwei-leisten-einstellen). Sonst: Ändere Startecke oder Richtung auf der Monitor-Karte. Prüfe die Zahlen je Seite gegen die Segmente der Leuchte. |
| Die Leuchte bleibt nach dem Stoppen an oder heller als vorher | Sie hat beim Start nicht auf die Abfrage geantwortet (die Antwort kommt auf UDP-Port 4002, den eine Firewall hereinlassen muss). |
| Die Farben ändern sich träge | Im Modus *Einzelfarbe* bekommt die Leuchte höchstens 10 Farben pro Sekunde. Nutze *Segmente*, wenn das Modell es unterstützt. |
