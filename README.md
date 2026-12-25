# Steam Controller Big Picture

Kleines Windows-Programm für den Steam Controller von 2026. Es ist für die Verbindung über den mitgelieferten Puck gedacht.

Wenn Steam beendet ist, startet ein kurzer Druck auf die Steam-Taste Steam im Big-Picture-Modus.

## Voraussetzungen

- Windows 10 oder Windows 11
- Steam
- Steam Controller (2026), verbunden über den Puck

## Installation

1. Das ZIP von der [Release-Seite](https://github.com/forbidden-kiwi/SteamControllerBigPicture/releases) herunterladen und entpacken.
2. PowerShell im entpackten Ordner öffnen.
3. Installation starten:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

Das Programm liegt danach unter `%LOCALAPPDATA%\SteamPuckButton\SteamPuckButton.exe`. Es startet bei der Windows-Anmeldung über die Aufgabe `SteamPuckButton`.

Die EXE ist nicht signiert. Falls Windows SmartScreen nachfragt, die Datei nur verwenden, wenn sie aus diesem Release stammt.

## Bedienung

1. Steam vollständig beenden, auch über das Symbol neben der Uhr mit **Steam beenden**.
2. Den Controller mit der Steam-Taste einschalten und warten, bis die LED weiß leuchtet.
3. Die Steam-Taste einmal kurz drücken und wieder loslassen.

Der Druck, mit dem der Controller eingeschaltet wird, startet Steam noch nicht. Kombinationen wie Steam+Y oder Steam mit einem Stick starten Steam ebenfalls nicht.

Wenn Steam schon läuft, hält sich das Programm zurück. Dann gilt das normale Verhalten von Steam: Die Steam-Taste holt Steam nach vorn, ein weiterer Druck öffnet Big Picture, sofern **Guide-Taste legt Fokus auf Steam** eingeschaltet ist.

## Protokoll

Das Programm schreibt nach:

```text
%LOCALAPPDATA%\SteamPuckButton\SteamPuckButton.log
```

## Beenden und Entfernen

Laufendes Programm beenden:

```powershell
& "$env:LOCALAPPDATA\SteamPuckButton\SteamPuckButton.exe" --stop
```

Vollständig entfernen:

```powershell
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1
```

## Selbst bauen

Dafür reicht der C#-Compiler von .NET Framework 4, der unter Windows normalerweise schon vorhanden ist:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Die fertige Datei liegt danach unter `dist\SteamPuckButton.exe`.

## Lizenz

MIT
