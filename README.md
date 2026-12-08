# Linux Terminal for Lethal Company

Makes the ship terminal behave like a Linux shell. Normal commands still work. Only you need it installed.

## Build

1. Install the .NET SDK (8 or newer): https://dotnet.microsoft.com/download
2. In this folder, run `dotnet build -c Release`
3. In r2modman, go to Settings > Import local mod and pick `bin/LinuxTerminal-VERSION.zip`.

That zip is also the one to upload to Thunderstore. Its store page comes from the `thunderstore` folder.

For a new release, raise the version in three places: `LinuxTerminal.csproj`, `src/Plugin.cs` and
`thunderstore/manifest.json`.

Built against game version 81. For another version, change the `LethalCompany.GameLibs.Steam` version in
`LinuxTerminal.csproj`.

## Keys

| Key | Does |
| --- | --- |
| Tab | Complete. Lists the options if there are several |
| Up / Down | Command history, kept between sessions |
| Ctrl+A / Ctrl+E | Start / end of line |
| Ctrl+Left / Ctrl+Right | Move by word |
| Ctrl+U / Ctrl+K / Ctrl+W | Cut to start / cut to end / cut word |
| Ctrl+Y | Put back what you cut |
| Ctrl+V | Paste |
| Ctrl+C | Drop the line, or answer "deny" to a confirmation |
| Ctrl+L | Clear the screen |
| Ctrl+D | Leave the terminal (on an empty line) |
| Left / Right | In `view monitor`, go to the previous / next player. Otherwise move the cursor |
| PageUp / PageDown, wheel | Scroll |
| Left Alt (hold) | Talk on a walkie talkie you carry, in any slot. Turns it on if it is off |
| Esc | Leave the terminal. Tab no longer does this |

Confirmations accept `y` and `n`.

## Commands

| Command | Does |
| --- | --- |
| `systemctl` | Status of the door, lights and teleporters |
| `systemctl start\|stop\|toggle <unit>` | Units: `door`, `lights`, `teleporter`, `inverse` |
| `door [open\|close]` | Toggles if you give no argument |
| `lights [on\|off]` | Toggles if you give no argument |
| `land` | Land the ship. Asks first |
| `sudo restart` | Start a new run at once. Host only, asks first |
| `tp [player]` | Teleporter. With a name, switches the radar to that player first |
| `itp` | Inverse teleporter |
| `tv list` | The videos of Mortar's Television mod |
| `tv <number\|name>` | Plays one for everyone. The host needs this mod too |
| `help` | A table of every command, including ones from other mods |
| `store` | A table of everything for sale |
| `clear`, `history`, `exit` | As in bash |

If another mod already has a `door`, `lights`, `tp` or `itp` command, that mod's version runs. `systemctl`, `land` and
`sudo` are always this mod's.

## Settings

`BepInEx/config/linuxterminal.cfg`, created on first launch. `TextSize` is 0.75 by default; 1 is the
game's own size. `MapResolution` (2) and `BodycamResolution` (3) sharpen `view monitor`, and `KeepRadarOn` leaves it on when you walk away. `InstantRestart` makes
`sudo restart` skip the fired cutscene; players without the mod still see it, and the game waits for them. On a moon,
the ship takes off first. `TalkOnWalkie` is the left Alt key and its hint. Themes: `ubuntu`, `dracula`, `gruvbox`, `green`, `vanilla`.

## Compatibility

Most mods work with this one, with nothing to set up. Some do the same things and should be removed, and a few need a
setting changed. They are listed under [Compatibility](thunderstore/README.md#compatibility) in the store page's readme.

## If it breaks

Check `BepInEx/LogOutput.log` for lines containing `Linux Terminal`. A line saying `Patch ... failed` names the part
that a game update broke.
