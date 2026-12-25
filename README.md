# Steam Controller Big Picture

A small Windows utility for the 2026 Steam Controller. It is intended for the connection through the included Puck.

When Steam is closed, a short press of the Steam button starts Steam in Big Picture mode.

## Requirements

- Windows 10 or Windows 11
- Steam
- Steam Controller (2026), connected through the Puck

## Installation

1. Download the ZIP from the [release page](https://github.com/forbidden-kiwi/SteamControllerBigPicture/releases) and extract it.
2. Open PowerShell in the extracted folder.
3. Run the installer:

```powershell
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

The program is then installed at `%LOCALAPPDATA%\SteamPuckButton\SteamPuckButton.exe`. It starts at Windows sign-in through the scheduled task `SteamPuckButton`.

The EXE is unsigned. If Windows SmartScreen asks for confirmation, use the file only if it came from this release.

## Usage

1. Exit Steam completely, including **Exit Steam** from the icon next to the clock.
2. Turn the controller on with the Steam button and wait until the LED is white.
3. Press the Steam button once, briefly, and release it.

The press that turns the controller on does not start Steam yet. Combinations such as Steam+Y, or Steam together with a stick, do not start Steam either.

If Steam is already running, this program stays out of the way. Steam then uses its normal button behavior: the Steam button brings Steam to the front, and a second press opens Big Picture, as long as **Guide Button Focuses Steam** is enabled.

## Log

The program writes to:

```text
%LOCALAPPDATA%\SteamPuckButton\SteamPuckButton.log
```

## Stop and uninstall

Stop the running program:

```powershell
& "$env:LOCALAPPDATA\SteamPuckButton\SteamPuckButton.exe" --stop
```

Remove it completely:

```powershell
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1
```

## Build from source

The C# compiler from .NET Framework 4 is enough. It is normally already present on Windows:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The built file is then at `dist\SteamPuckButton.exe`.

## License

MIT
