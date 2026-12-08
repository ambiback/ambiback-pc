# Microsoft Store: Paket und Einreichung

AmbiBack PC wird für den Store als **MSIX-Paket** eingereicht (Desktop-App mit `runFullTrust`). Der Store signiert das Paket selbst, ein eigenes Code-Signing-Zertifikat ist dafür nicht nötig. Setup und ZIP auf GitHub bleiben daneben bestehen.

## Was im Programm für das Store-Paket anders ist

AmbiBack PC erkennt, dass es aus einem Paket läuft (`AppPaths.IsPackaged`):

- **Daten:** Einstellungen, Geräteliste und Logs liegen immer in `%LOCALAPPDATA%\AmbiBack\PC` (Windows leitet das in den Paketordner um und löscht es beim Deinstallieren. Gibt es den Ordner schon von einer Setup- oder ZIP-Version, schreibt Windows dorthin: beide Versionen teilen sich dann Einstellungen und Geräteliste, und die Daten bleiben beim Deinstallieren erhalten). Der Programmordner ist schreibgeschützt.
- **Autostart:** über die Startup-Task des Pakets (`AmbiBackStartup`, anfangs aus). In den Optionen steht statt des Hakens ein Link zu *Einstellungen › Apps › Autostart*; der Run-Schlüssel in der Registry wird nicht angefasst.
- **Setup-Übernahme** (`SetupAutostart`) entfällt.
- **Updates** kommen nur über den Store (das Programm hat keinen eigenen Updater).

## Paket bauen

```powershell
.\installer\build-installer.ps1
.\installer\build-msix.ps1 -IdentityName <Name> -Publisher 'CN=<...>' -PublisherDisplayName '<Anzeigename>'
```

Die drei Werte stehen in Partner Center unter *App-Verwaltung › Produktidentität* (`Package/Identity/Name`, `Package/Identity/Publisher`, `Package/Properties/PublisherDisplayName`). Ergebnis: `D:\.build\ambiback-pc\release\dist\AmbiBack-PC-<Version>.msix`, Paketversion `<x.y.z>.0` (der Store verlangt 0 als vierte Stelle).

Im Release-Workflow (Tag `v<Version>`) wird das Paket automatisch gebaut und liegt im Artefakt des Workflow-Laufs. Dafür die Repository-Variablen `MSIX_IDENTITY_NAME`, `MSIX_PUBLISHER` und `MSIX_PUBLISHER_DISPLAY_NAME` anlegen (*Settings › Secrets and variables › Actions › Variables*). Ohne sie bekommt das Paket eine Test-Identität und kann nicht hochgeladen werden.

### Lokal testen

```powershell
.\installer\build-msix.ps1 -TestCertificate
```

signiert mit einem selbst erstellten Zertifikat (`CN=AmbiBack Test`). Zum Installieren das Zertifikat einmalig als Administrator vertrauen und dann das Paket öffnen:

```powershell
Import-Certificate -FilePath D:\.build\ambiback-pc\release\dist\AmbiBack-PC-test.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople
```

Vorher die installierte AmbiBack-Version beenden (es läuft nur eine Instanz). Vor der Einreichung das Paket mit dem *Windows App Certification Kit* prüfen (`appcert.exe` aus dem Windows SDK).

Das Kit läuft nur als Administrator:

```powershell
& "C:\Program Files (x86)\Windows Kits\10\App Certification Kit\appcert.exe" test -appxpackagepath D:\.build\ambiback-pc\release\dist\AmbiBack-PC-<Version>.msix -reportoutputpath $env:TEMP\wack.xml
```

Erwartet: Gesamtergebnis *PASS*. Der Test *Blocked executables* meldet `Process.Start` (öffnet Links und die Windows-Einstellungen) sowie die Zeichenfolgen „cmd“ (ein JSON-Feld der Govee-LAN-Befehle) und „dNX“ (Zufallstreffer in den Binärdaten), keines davon ist ein Programmaufruf; das ist ein Hinweis, kein Ausschlussgrund. Das Paket ist x64 und enthält nur den x64-WebView2-Loader, sonst schlägt *Platform appropriate files* fehl.

## Einreichung in Partner Center

1. App-Namen **AmbiBack PC** reservieren.
2. *Eigenschaften:* Kategorie *Dienstprogramme & Tools* (Unterkategorie optional), Datenschutzrichtlinie: `https://github.com/ambiback/ambiback-pc/blob/main/PRIVACY.md`, Support: `https://github.com/ambiback/ambiback-pc/issues`.
3. *Altersfreigabe:* Fragebogen ausfüllen (keine Nutzerinhalte, keine Käufe). Die Gesundheitsszenen erzeugen flackerndes Licht an den LEDs, nicht auf dem Bildschirm.
4. *Pakete:* die `.msix` hochladen. Bei *runFullTrust* fragt Partner Center nach einer Begründung, z. B.: „Desktop-App (WinForms, .NET Framework): nimmt den Bildschirm per DXGI Desktop Duplication auf und steuert Leuchten über UDP/TCP im lokalen Netz und über serielle USB-Ports.“
5. *Store-Einträge* Deutsch und Englisch: Texte aus [listing.md](listing.md), Screenshots aus [screenshots/](screenshots/) (`*_de.png` für Deutsch, `*_en.png` für Englisch, je 3 Stück, 1920×1080: Hauptfenster mit drei Monitoren, Hue-Assistent *Lampen auswählen*, Govee-Einstellungen). Sie zeigen echte Hue-Lampen und nachgebildete Govee-, LIFX-, Nanoleaf-, WLED- und OpenRGB-Geräte; Adressen, Status und die Monitorvorschau sind nachbearbeitet.
6. Einreichen. Die Prüfung dauert meist ein bis drei Werktage.

## Voraussetzungen beim Nutzer

- Windows 10 Version 1809 oder neuer (enthält .NET Framework 4.7.2).
- Microsoft Edge WebView2 Runtime für *Erweitert*, *Weboberfläche* und die Kalibriervideos: in Windows 11 enthalten, unter Windows 10 meist über Edge vorhanden. Fehlt sie, zeigen diese Ansichten einen Hinweis; die Steuerung und das Ambilight funktionieren ohne.
- Windows fragt beim ersten Start, ob AmbiBack im Netzwerk kommunizieren darf (Firewall). Ohne Freigabe für private Netzwerke werden Controller nicht gefunden.
