# Datenschutzerklärung / Privacy Policy – AmbiBack PC

*English below.*

## Deutsch

Stand: Dezember 2026

AmbiBack PC ist ein Windows-Programm für Ambilight. Es nimmt den Bildschirminhalt auf, berechnet daraus Farben und sendet diese an Leuchten in deinem lokalen Netzwerk oder per USB.

**Keine Erhebung personenbezogener Daten.** AmbiBack PC hat kein Benutzerkonto, keine Werbung, keine Analyse- oder Telemetriefunktion und sendet keine Daten an den Entwickler.

**Bildschirminhalt.** Das Bild wird nur im Arbeitsspeicher ausgewertet. Es wird weder gespeichert noch übertragen; an die Leuchten gehen nur die berechneten Farbwerte.

**Lokales Netzwerk.** Zum Finden und Ansteuern der Leuchten (AmbiBack-Controller, Philips Hue Bridge, WLED, Govee, OpenRGB, Nanoleaf, LIFX) sendet AmbiBack PC Broadcast-, mDNS- und Steuerpakete im lokalen Netzwerk. Diese Daten verlassen dein Netzwerk nicht.

**Dienste im Internet.** Nur in diesen Fällen verbindet sich AmbiBack PC mit dem Internet:

- *Hue Bridge suchen:* Findet die lokale Suche keine Bridge, fragt AmbiBack PC den Dienst `discovery.meethue.com` von Philips/Signify. Dabei wird deine öffentliche IP-Adresse an Signify übermittelt.
- *Kalibrier- und Demovideos:* Wenn du sie aufrufst, werden Videos von YouTube (Google) geladen. Es gelten die Datenschutzbestimmungen von Google.
- *Firmware-Update in der Ansicht „Erweitert“:* Wenn du dort ein Update startest, lädt der Controller die Firmware von GitHub.
- *Namen aus der Govee-App:* Nur wenn du in den Optionen einen Govee-API-Schlüssel einträgst, fragt AmbiBack PC beim Suchen die Geräteliste deines Govee-Kontos bei Govee (`openapi.api.govee.com`) ab, um Namen und Segmentzahl zu übernehmen. Dabei werden der Schlüssel und deine öffentliche IP-Adresse an Govee übermittelt. Es gelten die Datenschutzbestimmungen von Govee.

**Gespeicherte Daten.** Einstellungen, die Geräteliste und die Schlüssel der Hue Bridge und von Govee (mit Windows DPAPI verschlüsselt) werden nur lokal auf deinem PC gespeichert. Beim Deinstallieren der Store-App werden sie gelöscht, außer eine frühere Desktop-Version von AmbiBack PC hat den Ordner `%LOCALAPPDATA%\AmbiBack\PC` schon angelegt; dann teilen sich beide Versionen die Daten und sie bleiben erhalten.

**Kontakt:** https://github.com/ambiback/ambiback-pc/issues

## English

Last updated: December 2026

AmbiBack PC is a Windows program for ambient lighting. It captures the screen, computes colors from it and sends them to lights in your local network or over USB.

**No personal data is collected.** AmbiBack PC has no user account, no ads, no analytics or telemetry and sends no data to the developer.

**Screen content.** The picture is only processed in memory. It is neither stored nor transmitted; the lights receive only the computed color values.

**Local network.** To find and drive the lights (AmbiBack controllers, Philips Hue Bridge, WLED, Govee, OpenRGB, Nanoleaf, LIFX), AmbiBack PC sends broadcast, mDNS and control packets in the local network. This data does not leave your network.

**Internet services.** AmbiBack PC connects to the internet only in these cases:

- *Finding a Hue Bridge:* if the local search finds no bridge, AmbiBack PC asks the Philips/Signify service `discovery.meethue.com`. Your public IP address is sent to Signify.
- *Calibration and demo videos:* when you open them, the videos are loaded from YouTube (Google). Google's privacy policy applies.
- *Firmware update in the Full Control view:* when you start an update there, the controller downloads the firmware from GitHub.
- *Names from the Govee app:* only if you enter a Govee API key in the options, AmbiBack PC asks Govee (`openapi.api.govee.com`) for the device list of your Govee account when it searches, to take names and segment counts. The key and your public IP address are sent to Govee. Govee's privacy policy applies.

**Stored data.** Settings, the device list and the keys of the Hue Bridge and of Govee (encrypted with Windows DPAPI) are only stored locally on your PC. Uninstalling the Store app deletes them, unless an earlier desktop version of AmbiBack PC already created the folder `%LOCALAPPDATA%\AmbiBack\PC`; then both versions share the data and it is kept.

**Contact:** https://github.com/ambiback/ambiback-pc/issues
