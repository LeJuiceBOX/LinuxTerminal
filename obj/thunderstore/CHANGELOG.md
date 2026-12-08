# Changelog

## 1.11.1

- Fixed left Alt and the walkie talkie hint not doing anything.
- Works with DefaultKit. Other mods' walkie talkie keys, like its V, no longer turn the microphone on while you type in the terminal.

## 1.11.0

- Left and Right switch between players in `view monitor`.
- The walkie talkie hint is now on your HUD instead of the terminal's screen.
- The readme says which mods work with this one, which need a setting changed, and which you can remove.

## 1.10.0

- Hold left Alt to talk on a walkie talkie you carry, in any slot. If you have one, a hint in the bottom left says so. Turn it off with `TalkOnWalkie` in the config.

## 1.9.2

- `help` lists a command once, by its shortest name, when a mod gives it several.
- The bar along the top has no background, and its text is the color of your name in the prompt.

## 1.9.1

- `moons` is sorted by tier, easiest first.
- `store` has lines between categories.

## 1.9.0

- Added a gray bar along the top with the ship's credits and the time, or `orbit`. It replaces the game's credits box, which covered the text. Turn it off with `StatusBar` in the config.
- `store` and `help` are now tables.
- Added `ClearFirst` to the config, which clears the screen before `moons`, `store` and `help`. Off by default.

## 1.8.1

- Fixed the `tv` commands not finding the Television mod.
- `tv` now says why when it can't work.

## 1.8.0

- `tp` takes a player's name, and switches the radar to them first. Tab completes names.
- Added `tv list`. The list of videos is now a table, and works without a TV on the ship.
- `moons` leaves clear weather and free moons blank.

## 1.7.0

- Added `tv`, for use with Mortar's Television mod. It lists the videos, and `tv 3` or `tv name` plays one for everyone. The host needs this version too. Turn it off with `TvCommand` in the config.

## 1.6.0

- `sudo restart` now works on a moon too. The ship takes off first, and the new run starts in orbit.

## 1.5.1

- Updated the readme and changelog. The mod itself is the same as 1.5.0.

## 1.5.0

- `sudo restart` now restarts at once instead of playing the fired cutscene. Turn it off with `InstantRestart` in the config. Players without the mod still see the cutscene, and the game waits for them.

## 1.4.0

- `view monitor` stays on the terminal's screen after you walk away. Turn it off with `KeepRadarOn` in the config.
- Added `land`, which pulls the lever to land the ship. Asks first.
- Added `sudo restart`, which fires everyone and starts a new run. Host only, asks first.

## 1.3.0

- `moons` is now a table. Moons are colored by tier and weather by how dangerous it is.
- Redid the cursor, which was not drawn properly.

## 1.2.0

- The radar map and body cam in `view monitor` are sharper. Change it with `MapResolution` and `BodycamResolution` in the config.
- Fixed the game's old help page showing up when you reopen the terminal with the radar on, and when some mods open their menus.
- `other` now shows the same list as `help`.

## 1.1.0

- Fixed the terminal not scrolling down after a command.
- Text is now 75% of the game's size. Change it with `TextSize` in the config.
- `help` now lists every command in two columns, including ones from other mods.

## 1.0.0

- First release.
