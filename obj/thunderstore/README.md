# Linux Terminal

Makes the ship terminal work like a Linux shell. The game's own commands still work, and so do other mods' commands.

Only you need it, except that the `tv` commands need the host to have it too. Built for game version 81.

**Tab no longer closes the terminal. Use Esc.**

## What changes

- **Output scrolls** instead of wiping the screen after every command.
- **Tab completes** commands, shop items, moons and player names, including ones from other mods.
- **Up and Down** go through your command history, which is kept between sessions.
- **Bash shortcuts** like Ctrl+C, Ctrl+U, Ctrl+W and Ctrl+L.
- **`help`** is a table of every command, including ones from other mods.
- **`sudo restart`** instantly restarts the game. You get a new run right away, without sitting through the fired cutscene. Host only.
- **`moons`** is a table sorted by tier, with moons colored by tier and weather by danger.
- **`store`** is a table split by category, with discounts. Prices are green if you can afford them.
- **A status bar** along the top shows the ship's credits and the time, instead of a box covering the text.
- **`view monitor`** is sharper, and stays on the terminal's screen when you walk away.
- **Left and Right** switch between players in `view monitor`.
- **Walkie talkies** work in the terminal. Hold left Alt to talk.
- **Typing works right away** instead of after a one-second wait.
- **Confirmations** take `y` and `n`.
- **A colored prompt** like `you@ship:~$`, with five themes.
- **Smaller text**, so more fits on the screen.

## Commands

| Command | Does |
| --- | --- |
| `door` | Opens or closes the ship door. Also `door open` and `door close` |
| `lights` | Turns the lights on or off. Also `lights on` and `lights off` |
| `tp` | Teleports whoever is on the radar |
| `tp name` | Switches the radar to that player, then teleports them |
| `itp` | Starts the inverse teleporter |
| `land` | Lands the ship. Asks first |
| `sudo restart` | Instantly starts a new run. Host only, asks first |
| `systemctl` | Shows the state of the door, lights and teleporters |
| `systemctl start door` | Also `stop` and `toggle`, for `door`, `lights`, `teleporter` and `inverse` |
| `tv list` | Lists the TV's videos. Needs the Television mod |
| `tv 3` or `tv name` | Plays a video for everyone. Needs the Television mod |
| `clear`, `history`, `exit` | Same as in bash |

### Restarting

`sudo restart` ends the run for everyone. Credits, quota, items and ship upgrades are lost.

- On a moon, the ship takes off first. Anyone outside is left behind.
- It skips the fired cutscene for players with this mod. The game waits for everyone else to finish watching it.

### TV videos

The `tv` commands need [Television](https://thunderstore.io/c/lethal-company/p/Mortar/Television/) by Mortar.

- The host needs Linux Terminal too. Anyone else who has it can then pick videos.
- Everyone needs Television and the same videos to see what you picked.
- Television's `Channel` setting has to be on, which is its default.

## Keys

| Key | Does |
| --- | --- |
| Tab | Complete, or list the options |
| Up / Down | Command history |
| Left / Right | In `view monitor`, go to the previous / next player |
| PageUp / PageDown | Scroll |
| Left Alt (hold) | Talk on a walkie talkie you carry. Turns it on if it is off |
| Ctrl+A / Ctrl+E | Go to the start / end of the line |
| Ctrl+Left / Ctrl+Right | Move by word |
| Ctrl+U / Ctrl+K / Ctrl+W | Cut to the start / to the end / one word |
| Ctrl+Y | Put back what you cut |
| Ctrl+V | Paste |
| Ctrl+C | Drop the line, or say no to a confirmation |
| Ctrl+L | Clear the screen |
| Ctrl+D | Leave the terminal, on an empty line |
| Esc | Leave the terminal |

## Settings

In your mod manager's config editor, or `BepInEx/config/linuxterminal.cfg`.

| Setting | Default | Does |
| --- | --- | --- |
| `Theme` | `ubuntu` | Colors: `ubuntu`, `dracula`, `gruvbox`, `green`, or `vanilla` for the game's own |
| `Prompt` | `{user}@{host}:{dir}$` | What the prompt looks like |
| `Hostname` | `ship` | The `{host}` part of the prompt |
| `BlockCursor` | on | Block cursor instead of a thin line |
| `TextSize` | 0.75 | Text size. 1 is the game's own |
| `StatusBar` | on | Credits and time along the top, instead of the game's credits box |
| `KeepSession` | on | Keep what's on screen when you leave and come back |
| `ShowMotd` | on | Short login message instead of the game's welcome page |
| `ClearFirst` | off | Clear the screen before `moons`, `store` and `help` |
| `ScrollbackLines` | 120 | Lines to keep. Lower it if typing stutters |
| `WheelLines` | 3 | Lines the mouse wheel scrolls |
| `ShipCommands` | on | All the ship commands above |
| `InstantRestart` | on | `sudo restart` skips the fired cutscene |
| `TvCommand` | on | The `tv` commands |
| `TalkOnWalkie` | on | Left Alt talks on a walkie talkie, with a hint on your HUD |
| `KeepRadarOn` | on | `view monitor` stays on when you walk away |
| `MapResolution` | 2 | How much sharper the radar map is. 1 is the game's own |
| `BodycamResolution` | 3 | How much sharper the body cam is. Costs the most FPS |

## Compatibility

Most mods work with Linux Terminal, with nothing to set up. The game still runs its own commands and other mods' commands, so anything they add to the terminal keeps working. New commands, shop items and moons also tab complete and show up in `help`, `store` and `moons`.

These are supported specifically:

| Mod | Together with Linux Terminal |
| --- | --- |
| LethalLevelLoader | Its moons are in the `moons` table, and its sorting and filtering still work |
| WeatherRegistry | Custom weather shows up in `moons` by name |
| TerminalApi | Its commands are in `help`, with their descriptions |
| InteractiveTerminalAPI | Its menus are in `help`, and get the keyboard to themselves while open |
| TwoRadarMaps | Left and Right switch the terminal's radar and leave the ship's alone |
| ReservedItemSlotCore | A walkie talkie in a reserved slot works in the terminal |
| DefaultKit | Hold left Alt to talk on its walkie talkie in the terminal. Its V key just types there |
| Television | Adds the `tv` commands |

If another mod has a command with the same name, `door`, `lights`, `tp` and `itp` run the other mod's. `land`, `sudo`, `systemctl`, `help`, `clear`, `history` and `exit` run this one's.

### Remove these

Linux Terminal already does what they do, and they get in each other's way.

| Mod | What you have instead | What goes wrong with both |
| --- | --- | --- |
| [Terminal History](https://thunderstore.io/c/lethal-company/p/NotAtomicBomb/Terminal_History/) by NotAtomicBomb, [TerminalHistory](https://thunderstore.io/c/lethal-company/p/deemodev/TerminalHistory/) by deemodev | Up and Down | Both answer the same keys |
| [LethalAutocomplete](https://thunderstore.io/c/lethal-company/p/red_eye/LethalAutocomplete/), [PowerUserTerminal](https://thunderstore.io/c/lethal-company/p/Valafi/PowerUserTerminal/), [BetterTerminal](https://thunderstore.io/c/lethal-company/p/Computerdores/BetterTerminal/) by Computerdores | Tab, Up and Down | Both answer the same keys |
| [FastSwitchPlayerViewInRadar](https://thunderstore.io/c/lethal-company/p/kRYstall9/FastSwitchPlayerViewInRadar/) | Left and Right in `view monitor` | Each press switches twice |
| [TermSpeak](https://github.com/KodiCraft/TermSpeak) | Hold left Alt | It has you talking the whole time |
| [Terminal Clock](https://thunderstore.io/c/lethal-company/p/NotAtomicBomb/Terminal_Clock/) | The status bar | Two clocks in the same corner |
| [TerminalFormatter](https://thunderstore.io/c/lethal-company/p/mrov/TerminalFormatter/) | The `moons` and `store` tables | Both redraw the same pages |
| [lammOS](https://thunderstore.io/c/lethal-company/p/lammas123/lammOS/) | Much of the same | Both rework the whole terminal |

### You don't need these anymore

They shouldn't get in the way, but Linux Terminal covers what they do.

| Mod | What you have instead |
| --- | --- |
| [BetterTerminal](https://thunderstore.io/c/lethal-company/p/rooni/BetterTerminal/) by rooni | Typing works right away |
| [QuickRestart](https://thunderstore.io/c/lethal-company/p/AllToasters/QuickRestart/), [QuickTerminalRestart](https://thunderstore.io/c/lethal-company/p/Clementinise/QuickTerminalRestart/) | `sudo restart` |
| [MoreTerminalCommands](https://thunderstore.io/c/lethal-company/p/NavarroTech/MoreTerminalCommands/) | `door`, `lights`, `tp` and `itp`. Keep it if you use `lockdoor` |
| [ExtraTerminalCommands](https://thunderstore.io/c/lethal-company/p/Beauver/ExtraTerminalCommands/) | `door`, `lights`, `tp` and `itp`. Keep it if you use its others, like `launch` and `horn` |

### Change a setting in these

| Mod | Change |
| --- | --- |
| [GeneralImprovements](https://thunderstore.io/c/lethal-company/p/ShaosilGaming/GeneralImprovements/) | Set `TerminalHistoryItemCount` to 0 and `TerminalFastCamSwitch` to false. Both mods use the arrow keys |
| [TerminalCommander](https://thunderstore.io/c/lethal-company/p/Tronald/TerminalCommander/) | Move its Ctrl+W, Ctrl+E and Ctrl+D hotkeys. Those are shell shortcuts here, so cutting a word with Ctrl+W would also set off the teleporter |
| [darmuhsTerminalStuff](https://thunderstore.io/c/lethal-company/p/darmuh/darmuhsTerminalStuff/) | Turn off `TerminalShortcuts` and `TerminalClock`. It does many of the same things, so using just one of the two is better |
