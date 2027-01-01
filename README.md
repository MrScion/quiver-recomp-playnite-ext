# Quiver Library for Playnite

A [Playnite](https://playnite.link) library extension that imports the apps from
[Quiver Launcher](https://github.com/tgeorgiadis/quiver-launcher) (recompilations and PC ports)
into your Playnite library, as a library named **Recomps** with **Quiver Launcher** as the games' source.

Quiver stays in charge of everything that touches the files: Playnite only shows the
install status and starts the games. Works with **Quiver Launcher 4** (its portable copy or
its installer) and with Quiver Launcher 3.

## Features

- **Import**: only the apps installed in Quiver are added to Playnite (same install rules
  Quiver itself uses) — install new games from Quiver Launcher, then update the game library.
  A game uninstalled later stays in Playnite as not installed, keeping its play time and
  stats, and can be reinstalled from Playnite. The status is refreshed every time Playnite
  updates its game library.
- **Install / Uninstall**: Quiver does the work; Playnite only updates the status. Quiver
  Launcher 4 has no command line, so Playnite's buttons open Quiver on the game's page
  (`quiverlauncher://app/<slug>`): install or uninstall it there, and Playnite marks it once
  Quiver's library (`installs.json`) has changed (cancel the wait any time; it also ends if
  Quiver is closed). With Quiver Launcher 3 they run Quiver in the background
  (`--download` / `--uninstall`).
- **Play**: starts the program that runs the game directly, so play time is tracked by
  Playnite. Many ports also ship a launcher or settings tool, a second renderer or an
  editor: those become the game's other actions (game menu), for example **Setup**.
  See [Executables database](#executables-database).
- **Play through Quiver Launcher** (setting, Quiver Launcher 4 only, off by default): Play
  starts the game through Quiver (`QuiverLauncher.exe --launch <app id>`, as Quiver's own
  desktop and Steam shortcuts do), so Quiver syncs its cloud saves first, backs the saves up
  afterwards and counts the play time. This extension's choice of program, arguments,
  environment and display settings don't apply then.
- **Last played**: games started from Quiver update Playnite's last played time on the next
  library update, the most recent one winning. Quiver Launcher 4's files are never written
  (it keeps the time in `installs.json`); with Quiver Launcher 3, starting a game from
  Playnite also updates Quiver's `LastPlayed.txt`. Quiver Launcher 4's play time goes to
  games imported for the first time only; Playnite's own play time is never replaced. Can
  be turned off in the settings.
- **Artwork and links** (Quiver Launcher 4): the icon, cover and background chosen for the
  app on quiverlauncher.com, and a link to its page there. Repositories and mod sites
  still come from the Quiver Launcher 3 library left from before, when there is one.
- **Games installed by their own installer**: some ports ship an installer or builder that
  puts the game in a folder of your choice (Tekken 6, Tekken Tag Tournament 2, Burnout
  Revenge, Super Mario Galaxy, ...). If you install the game inside the app's folder (for
  example `<app>\game\`), Play finds it there; the installer stays available as **Setup**.
  Anywhere else, pick the game's program once with **Choose game executable...**.
- **Game menu** (right-click a game → **Recomps (Quiver Launcher)**): **Open saves folder**,
  **Choose game executable...** (any program becomes Play; inside the app's folder it is
  stored relative to it, so moving Quiver's library keeps it), **Use the default game
  executable** and, with the experimental achievements setting on, **Export achievements for
  Playnite Achievements (experimental)...**.
- **Portable installs** (setting, off by default): creates the file that makes each app keep
  its saves and settings in its own folder instead of AppData (usually `portable.txt` next
  to its program). Apps that already have data in their usual folder are left alone, and
  you are told once.
- **Save backups with Ludusavi** (setting, off by default): for the
  [Ludusavi extension for Playnite](https://github.com/mtkennerly/ludusavi-playnite), which
  doesn't know these games. On every library update the extension writes a Ludusavi
  secondary manifest listing each game by its Playnite name with its save folders (portable
  and AppData), and adds it once to Ludusavi's `config.yaml` (keeping `config.yaml.bak`).
  The Ludusavi extension then backs them up when you close each game, to the folder set in
  its settings. Only games whose save folders are known are included.
- **Achievements in Playnite Achievements** (setting, **experimental**, off by default): shows the
  achievements of these games in the [Playnite Achievements](https://github.com/justin-delano/PlayniteAchievements)
  extension (4.3 or later), which announces the unlocks while you play. On every library
  update, each installed game whose achievement file is understood gets a CSV with all its
  achievements in the extension's data folder (`achievements\<game>.csv`), and that CSV is
  set as the game's linked file in Playnite Achievements. While the game runs, the CSV follows
  its unlocks. Games with another linked file, achievements of their own or a provider you
  chose are left alone, and a link you remove isn't made again. A RetroAchievements set found
  only by the game's name is replaced. Playnite Achievements has no
  official way for other extensions to do this, so a future version may stop allowing it:
  then use **Export achievements for Playnite Achievements** in the game menu and link the CSV
  by hand (its achievement editor → **Link File**). See [Achievements](#achievements).
- **Update**: main menu → **Recomps (Quiver Launcher) → Update all Quiver apps** opens Quiver
  Launcher 4, which updates its apps itself, or runs Quiver Launcher 3's `QuiverLauncher --update`.
- Games that Quiver lists more than once (different ports of the same game) get the
  project name added, for example *Mario Kart 64 (SpaghettiKart)*.
- English and Spanish interface.

## Requirements

- Playnite 10 (SDK 6.16 or newer).
- Quiver Launcher 4 for Windows (portable or installed), or Quiver Launcher 3.

## Installation

1. Download `QuiverLibrary_<version>.pext` from the releases page.
2. Double-click it (or drag it onto Playnite) and restart Playnite.
3. Open **Add-ons → Extension settings → Libraries → Recomps** and set the
   **Quiver Launcher folder**: the folder of Quiver's program. For a portable Quiver
   Launcher 4, the one holding `QuiverLauncher.exe` and `portable.txt` (its files are in
   `data\` there); for an installed one, the installer's folder (its files are in
   `%AppData%\com.quiverlauncher.app`); for Quiver Launcher 3, the one holding
   `QuiverLauncher.exe`, `Update.exe` and `current\`. The settings page shows which Quiver
   and library were found. Leave it empty to use the default install locations
   (`%LocalAppData%\Quiver Launcher`, then `%LocalAppData%\QuiverLauncher`).
   Games keep their id across the update to Quiver Launcher 4 (the app's folder name), so
   nothing has to be imported again.
4. Update the game library (**Main menu → Update Game Library → Recomps**).

## Main menu (Recomps (Quiver Launcher))

| Item | What it does |
|---|---|
| Install from Quiver library... | Searchable list of the apps in Quiver's library that aren't installed. Quiver Launcher 4: opens the chosen one's page in Quiver and, once you have installed it there, adds it to Playnite. Quiver Launcher 3: installs it with `QuiverLauncher --download`. Apps only in Quiver's catalog must be added to its library from Quiver first. |
| Update all Quiver apps | Quiver Launcher 4: opens Quiver, which updates its apps itself. Quiver Launcher 3: runs `QuiverLauncher --update` and refreshes the install status. |
| Refresh install status | Re-reads Quiver's library without importing new games. |
| Open Quiver Launcher | Opens Quiver. |
| Settings... | Opens the extension settings. |

## Notes

- Unless **Play through Quiver Launcher** is on, games are started without going through
  Quiver, so they are not updated before launching (Quiver Launcher 4 updates its apps on
  its own while it runs).
- If a game has several executables, no database entry, and none of them can be told
  apart from the others, choose its program with **Choose game executable...** (or open it
  once from Quiver and choose the executable there).
- Avoid installing or uninstalling the same app from Quiver's window and from Playnite at
  the same time.

## Executables database

Quiver keeps a single executable per app. The extension knows more about the apps that
ship several programs, from `src/QuiverLibrary.Core/Executables/executables.json`: which
one starts the game (with its arguments, e.g. `--play` for launchers that can skip their
window) and which ones are offered as other actions. Every entry names its source,
usually the project's README. The executable picked in Quiver doesn't override an entry;
one chosen from the game menu does.

- `file` is relative to the app's folder; its file name and folder names may contain `*`/`?`
  (the highest version wins). With `"searchSubfolders": true` it is a file name looked for in every
  subfolder, the shallowest one winning: for games whose installer lets you choose where
  they go.
- `arguments` may use environment variables (`%LOCALAPPDATA%`), `{AppDir}` (the app's folder)
  and `{ExeDir}` (the program's folder). The play program may also take `environment`, a list of
  `name`/`value` variables expanded the same way, for runtimes that need what their own launcher
  sets (Crash of the Titans' MojoRecomp runtime), and `"hideConsole": true` for console programs
  that open the game window themselves; the extension then starts that process itself.
- The play program may also take `launch`, a program relative to `file`'s folder that is started
  instead (the engine behind a launcher, with the launcher's arguments; `file` still marks where
  the game is, and is started as is while `launch` isn't there), `"borderless": true` to turn the
  game window into a borderless one covering its monitor (when the game's own full screen option
  doesn't work), and `{XboxLanguage}` in arguments and `environment`: Playnite's language as an
  Xbox 360 language number (ReXGlue's `REX_USER_LANGUAGE`).
- `{GamesDir}` is the shared games folder: the "Games folder" setting (General tab) or, when it is empty,
  `games` next to Quiver's `Apps` folder (`<Quiver>\games`): for games whose compiler or installer refuses a folder inside the app's
  own. It may start the play program's `file`, and be used in arguments, `environment`,
  `userData.local`, `achievements.file`, `setup.built` and `setup.defaultInstallDir`.
- `userData` says where the app keeps its saves: `portable` (the marker file's name,
  `builtin` when it always uses its own folder, or `none`), `appData` (environment
  variables allowed), `local` (relative to the app's folder) and `saves` (inside both;
  several folders or files separated by `;`). It feeds **Open saves folder**, portable
  installs and the Ludusavi backups.
- `achievements` says whether the app has achievements: `kind` (`rexglue`, `retroachievements`,
  `ps4trophy`, `custom`, or `none` when checked and there are none), `file` (where it records
  the unlocks, relative to the app's folder or with environment variables; several places
  separated by `;`, the one in use first) and `retroAchievementsId` (the game on
  retroachievements.org). An entry may hold only `userData` or `achievements`: its programs
  are then chosen automatically.

Apps without an entry: the play action is the only candidate left after dropping
setup/uninstall/crash helpers and then launchers (`*launcher*`, `*config*`, ...); the
executable picked in Quiver only settles a remaining tie. Every other candidate becomes
an other action, a single launcher being called **Setup**; more than eight are taken as
bundled build tools and none is offered.

On every library update, installed apps with several programs and no entry are written
to `executables.local.json` in the extension's data folder
(`ExtensionsData\a48d03b5-791b-4b3c-ad89-1c8c88e81dd2\`) with `"reviewed": false`,
and listed in `extensions.log`. Those entries are rewritten automatically and are only a
record. Edit one and set `"reviewed": true` to use it: it is then kept as is and wins
over the shipped database. Reviewed entries are welcome as contributions to
`executables.json`.

Other actions written by the extension are the non-play file actions whose path starts
with `{InstallDir}\`; they are replaced on every update. Any other action you add to
these games is left alone (give your own a full path rather than `{InstallDir}`).

## Achievements

Some recomps have achievements, but each keeps them its own way, and the Playnite
Achievements extension knows none of these games. What the extension does today
(**experimental**):

- **Recorded in a file the extension can read**: linked in Playnite Achievements, see the
  setting above. Bloodborne (`CUSA00207\trophies.txt`, with the full list and icons in
  `trophy_cache\`) and the ReXGlue ports of Xbox 360 games that `executables.json` marks as
  `rexglue` (Spider-Man: Edge of Time, NeverDead, Silent Hill: Downpour, The Darkness...). The names, points and icons
  of the ReXGlue ones come from the game's own `default.xex`; when it can't be read
  they are listed as "Achievement N". Sonic Unleashed, Super Mario 64
  (Ghostship), F-Zero X (G-Diffuser) and Twilight Princess (Dusklight) also record theirs in a
  file, already listed in `executables.json`, but not read yet.
  - *Nothing is lost*: what is unlocked in Playnite stays unlocked, with the first date it was
    unlocked. A ReXGlue recomp that forgot it (deleted and installed again, new profile) gets it
    back in its own file, with the game closed and once the game has created its data folder; the
    file before is copied to `achievements\backup` in the extension's data folder. If Playnite is
    the one that is new, it reads them from the game.
  - *Trophies of the PS3 version*: when RPCS3 has trophies unlocked for the same game (found by the
    achievements' names), a notification offers to unlock them in the ReXGlue recomp too, with
    their date. Say yes if you moved your save. Also in the game menu: **Bring PS3 trophies from
    RPCS3 (experimental)...**. RPCS3's files are only read. It looks in the emulators set up in
    Playnite, in RetroBat's folder and in the RPCS3 programs set in Playnite Achievements.
- **RetroAchievements built in** (Silent Hill; also The Minish Cap, not checked again): the
  unlocks go to your RetroAchievements account. In Playnite Achievements, set the game's
  provider to RetroAchievements and its game ID by hand (Silent Hill **11252**, The Minish
  Cap **559**; also stored as `retroAchievementsId`). The extension adds no platform to
  these games, so Playnite Achievements allows that override. Log in to RetroAchievements
  inside the port so it can unlock them. Other recomps of games that have a
  RetroAchievements set don't report to it, so playing them unlocks nothing there.
- **No local file**: Dead Rising 2 (Case Zero / Case West) sends them to a XenonLive account.

## Changelog

**0.4.22**
- F-Zero AX, the arcade game inside F-Zero GX (FZGX-Native), is a game of its own in Playnite, with its own cover and play
  time, and Play opens it after the logos, with no menu. F-Zero GX stays as it was. They share their save, as in the port, and are
  installed, updated and uninstalled together. Needs FZGX-Native 0.2.4 or later.
- Dead Rising 2: Case Zero (Case Zero Recomp Forward): Play starts the game without its start window, and its saves are
  found in the Saved Games folder.
- Executables database: with `gamesAreExtra`, the `games` of an app are added next to it instead of taking its place.

**0.4.21**
- Stunt Race FX (Remastered): Play starts v1.3 and later, which no longer have a Builder. Its saves are found in `save`.
- Super Mario Galaxy (Nebula): Play starts v2, and its saves are found in the new `data` folder.

**0.4.20**
- New "HD Textures" tag in Playnite, to filter the games with HD textures: give the app a tag with that name in Quiver
  Launcher and it is added on the next library update, also to games already imported. Removing it in Quiver removes it here.

**0.4.19**
- Crash Team Racing: Nitro-Fueled (OCTR): Play starts the game without the launcher's window; the launcher is still among
  the game's other actions. Its saves are found in the new `data` folder, for **Open saves folder** and the Ludusavi backups.

**0.4.18**
- OpenGOAL: Jak and Daxter: The Precursor Legacy, Jak II and Jak 3 are now three games in Playnite, each with its own
  cover, play time and saves, and Play starts them without OpenGOAL Launcher. Only the ones set up in the launcher are
  imported. The launcher becomes a tool: it is in the extension's menu and among the other actions of each game, and
  it is still where the games are installed, updated and uninstalled. The launcher's own entry in Playnite is marked
  not installed. Needs the launcher's installation folder to be `games` in its own folder in Quiver's Apps folder;
  with any other, the launcher is imported as before.
- Executables database: `games` splits a launcher into its games, each with a `key`, a `name` and an app's fields
  (`play`, `others`, `userData`...), and `setup.built` to tell whether it is set up. `catalogGame` is its slug in
  Quiver's catalog, for the cover.

**0.4.17**
- Save folders of six more games, for **Open saves folder** and the Ludusavi backups: Mario Kart DS, Super Mario World,
  Heavenly Sword, Paper Mario: Color Splash, Capcom Fighting Jam and Metroid: Samus Returns.
- Saves now also found in Mario Kart Wii when the game is set up in the games folder, in Twilight Princess (Dusklight)
  in portable mode, and in Super Paper Mario with the European disc. Until now, those saves were not backed up.

**0.4.16**
- Experimental achievements setting: no unlocked achievement is lost. Playnite keeps what was unlocked, always with
  the first date, and gives it back to a ReXGlue recomp that was deleted and installed again. Until now, those
  achievements were locked again in Playnite too.
- Trophies unlocked in RPCS3 for the PS3 version of a game can be brought to its ReXGlue recomp, for saves moved from
  one to the other: a notification offers it, once per game, and it is also in the game menu.

**0.4.15**
- Games get the "PC (Windows)" platform, also the ones already in Playnite without a platform; a game with a platform
  keeps it. Without one, Playnite Achievements looked them up in RetroAchievements by name and showed the original
  console game's set, which a recomp doesn't unlock. Games with RetroAchievements built in (Silent Hill) stay without
  a platform, so that their set can be chosen by hand.
- Experimental achievements setting: a game whose own achievements can be read shows those instead of a
  RetroAchievements set found by name. A set you chose stays, and your RetroAchievements account isn't touched.
- Names, descriptions, points and icons also from games with an LZX-compressed `default.xex` (Street Fighter III: 3rd
  Strike Online Edition, until now "Achievement 1", "Achievement 2"...).
- Silent Hill: Downpour: achievements (the place of its unlocks file comes from ReXGlue's code, not seen yet in a
  played install).

**0.4.14**
- Experimental achievements setting: they now reach Playnite Achievements (4.3 or later) by themselves. Every library
  update links each game's CSV there, and the CSV follows the unlocks while you play, so they are announced at once.
  Before, you had to import the CSV by hand after each session. Games linked or set up by you are not changed.
- ReXGlue games list all their achievements before the first unlock.
- Hyrule Warriors: Age of Calamity: new location of the game and its saves since its version 0.3
  (`dist\windows\AoC-Recomp.exe`). With an older version, update it or choose its program from the game's menu.

**0.4.13**
- Fixed a game that was in Playnite twice when its folder's name in Quiver changed only in upper or lower case: one of
  the two stayed installed. The hidden one (or the second) is now marked not installed, and no new copy is added.

**0.4.12**
- New entry: Enter the Matrix Remastered (starts the game without its launcher; its launcher is another action).
- The Legend of Zelda: Phantom Hourglass starts through Phantom Tracks, the app that replaced the standalone one, with
  Spirit Tracks and the launcher as other actions. The first time, its launcher offers to import your ROM and saves.
- GoldenEye 007: Reloaded: its new launcher is another action, and the game shows as "Setup pending" without its files.
- Fixed "Setup" for Silent Hill: Book of Memories (the installer's name changed) and Tekken Tag Tournament 2 Ultimate
  Edition (it opened the old launcher instead of Golden Fist Launcher).

**0.4.11**
- Ports with a `recomplauncher.json` that were set up with their own program (no `recompdata` folder, such as Pokémon
  Legends: Arceus) now find their game files and saves in their own folder, and saves listed only as folders to open
  are found too (Killer Instinct).
- New `{LanguageCode}` variable for play programs: Playnite's language as a two-letter code. Star Fox: Assault uses it
  to start in your language.
- Entries for Geist, Bloody Roar II, A Link to the Past (HD fork), Buffy the Vampire Slayer (BtVS recomp), Secret of
  Evermore (Evertopia) and Mario Kart Arcade GP 2 (OpenGP, with GP 1 and OpenGP's launcher as other actions): they
  start the game itself instead of its builder or a console script.

**0.4.10**
- Summary notifications: what a library update finds for several apps (games to set up again after a Quiver update,
  apps not made portable, new GitHub releases of apps outside Quiver) is shown in one notification per kind, with
  the number of apps and their names and versions, instead of one notification per app. Clicking it acts on the app
  when there is only one, or lets you choose which one. Games still waiting to be set up again stay in the summary
  until they are done.

**0.4.9**
- Updating the library (and "Refresh install status") now also marks as not installed the games whose app is no
  longer in Quiver Launcher's library at all (removed from it, its entry deleted...); before, Playnite left them
  installed because the library no longer returned them.

**0.4.8**
- New setting "Installed only with this Quiver tag" (General): when set (for example to a "working" tag you give
  your apps in Quiver Launcher), only the apps installed in Quiver that have that tag are installed in Playnite. The
  other installed apps are still imported, as not installed, and become installed once tagged in Quiver and the
  library is updated. Empty (the default) keeps the old behaviour. Apps outside Quiver are not affected.

**0.4.7**
- Apps outside Quiver Launcher: an entry with `standalone` (GitHub repository and release file pattern) is imported
  from its folder in the apps folder like a Quiver app, even though Quiver does not know it. Playnite installs it
  from the latest GitHub release (zip only, checked against GitHub's SHA-256 when given, unpacked over the folder
  without deleting anything), uninstalls it to the Recycle Bin, checks GitHub for a new release at most every six
  hours when the library is updated (a notification installs it) and offers "Check GitHub for a new version..." in
  the game menu.
- First one: Jet Set Radio Future (Jet2, `2Jet2Set/Jet2`): Play is `Jet2.exe`, its launcher is another action.

**0.4.6**
- BLiNX 2: Play is the installed game (`game\BLiNX2.exe`) instead of the setup wizard, which becomes "Setup".
- Astro Bot: Play is `AstroHybrid.exe --play`, which starts the game with the settings chosen in its app, without
  a console window; save folders added.
- Sonic the Hedgehog (2006): the common display settings (fullscreen and internal resolution) on portable installs.
- Dino Crisis, Astro Bot and Sonic the Hedgehog (2006) are also matched by folder name.

**0.4.5**
- Executables database: Shadow the Hedgehog (NukkoroRecomp: plays the built game, with Settings, Mod Manager and
  Setup), Power Stone 1 and 2 (Energy Rocks, from the shared games folder, with the common display settings) and
  Pikmin 4 (Pluckomp: plays without the launcher's window, "Setup pending" until the launcher has built it).

**0.4.4**
- Resident Evil Outbreak: Play asks for File #1 or File #2; each one selects its game in the launcher's
  `data\settings.json` and opens the launcher on it (the game can't be started without it: the launcher passes it
  the controller and the audio). It is also matched by folder name now, as Quiver Launcher 4 gives no repository.
- Executables database: `playChoices` (several play actions for one app, Playnite asks which one) and
  `jsonSettings` (top-level string values written into a program's JSON settings file just before it starts).

**0.4.3**
- Apps that ship a `recomplauncher.json` (the setup file Quiver Launcher 4.3 reads too) and have no executables
  database entry are played as that file says: its start program with its arguments and environment
  (`RECOMPLAUNCHER=1`, so the port skips its own launcher window), without the player's game copy, which the port
  keeps after its setup. "Setup pending" comes from its `prepare.done` files, the setup program is offered as "Setup"
  when it can be opened on its own, and its `saves` are used for the save folder menu and Ludusavi.
- An entry's `setup.built` may name several files with `;`: all of them have to be there.

**0.4.2**
- Executables database: entries for Silent Hill: Origins (Native PC Port: plays `sho.exe`, the launcher as Setup),
  Burnout 3 (Takedawn), Star Fox: Assault, Jet Set Radio Future (jsrf-recomp: plays the game itself instead of its
  `.cmd`), Boom Boom Rocket Revolution (`--play`), Stunt Race FX Remastered, Sly Cooper (SafeHouse) and Crash Team
  Racing Nitro-Fueled's new project (launcher, plus "Play without launcher"). They are matched by folder name, as
  apps added from Quiver Launcher 4's catalog don't say their repository.

**0.4.1**
- Quiver Launcher 4.3 support: a portable copy now saves the paths inside its folder as relative ones (`./Apps/...`
  in `installs.json` and `apps-folder.json`). They are read as Quiver reads them, so every installed game keeps its
  folder and id (before, games whose install folder name differs from the catalog's showed as not installed).
- Apps without an executables database entry also use the programs picked in Quiver's launch options to settle a tie.

**0.4.0**
- Quiver Launcher 4 support. Version 4 is a rewrite with new library files and no command line: the library is
  read from its data folder (`library.json`, `catalog.json`, `installs.json`, `apps-folder.json`; portable copy or
  installer), games keep the same id (the app's folder name, which Quiver 4 kept for every app), Install and
  Uninstall open Quiver on the game's page and wait for it to finish, and Update all opens Quiver. Quiver Launcher 3
  keeps working as before.
- New "Play through Quiver Launcher" setting (Quiver Launcher 4 only, off by default): Play runs
  `QuiverLauncher.exe --launch <app id>`, so Quiver's cloud saves, save backups and play time work.
- Quiver Launcher 4's last played time (read only, its files are never written), play time for newly imported
  games, cover and background art, and a link to the app's page on quiverlauncher.com.
- Apps without an executables database entry use the program Quiver Launcher 4 starts to settle a tie, and the
  program the player picked in Quiver (or the one a Windows installer installed) as it is.
- The setup reminders ("Quiver has updated ...") use the download hash Quiver Launcher 4 records.

**0.3.15**
- inFamous: Play now finds the game the setup built in the shared games folder (`{GamesDir}\<folder>\inFamous.exe
  --play`), with its save folder, the common display settings (`infamous-recomp\settings.ini`) and the reminder
  on uninstall.
- New entries: Sonic the Hedgehog (2006) (Marathon Recompiled), Fighting Vipers and Fighters Megamix (their
  launchers' `--play`, straight into the game with the disc and options chosen in the launcher).

**0.3.14**
- New "Close the game with Select + Start on the gamepad" setting (General tab, on by default): holding Select
  (Back, View, −) and then pressing Start closes the running recomp, first as with its window's close button and,
  if it is still open 5 seconds later, by ending its programs (the one Playnite started, its children and anything
  running from the game's folders). Xbox-style (XInput) controllers only.

**0.3.13**
- Hyrule Warriors: Definitive Edition: Play is `play\hwder.exe` in the shared games folder (`{GamesDir}`, any
  folder name), where its setup builds the game; the uninstall warning points there too.
- Hyrule Warriors: Age of Calamity: saves are `profile\save`, its backups and the account file (no longer the
  whole profile with its caches).

**0.3.12**
- The Legend of Zelda: Ocarina of Time 3D (TriAevum): Play is `Echoes_of_Time.exe` (the game's new name since
  v0.8.0; `TriAevum.exe` no longer exists); saves folder `data\savedata`.

**0.3.11**
- New "Games folder" setting (General tab): where games built or installed outside their app folder live
  (`{GamesDir}`), for PCs that keep them somewhere other than `<Quiver>\games`. Empty keeps the old folder.

**0.3.10**
- Cadence of Hyrule: Play is `cadence.exe` where its installer put it in the shared games folder (`{GamesDir}`,
  any folder name), no longer a leftover build program inside the app folder; saves next to it.

**0.3.9**
- 12 new entries: Luigi's Mansion 3 (Hotel Luigi, `--play`), The Legend of Zelda: A Link to the Past
  (`zelda3.exe` without its launcher), Killer Instinct Gold, Dead or Alive 3 (doa3-re), Illusion of Gaia, Bloody
  Roar Extreme (European program; the USA and Japan ones as other actions), Blinx: The Time Sweeper, BLiNX 2,
  Alone in the Dark: The New Nightmare, Hyrule Warriors: Age of Calamity (EXCUUUUSE ME PRINCESS), Mario & Luigi:
  Brothership and The Darkness. Play program, saves folder, setup kind and, where the game has one, display
  settings (full screen and internal resolution) for each.

**0.3.8**
- Bayonetta 3 (Witch Time): the saves folder is `build\userdata\save` (where the game really writes them), for the
  saves menu and Ludusavi.

**0.3.7**
- Perfect Dark Zero Reinstated: Play is `PDZReinstatedTU3.exe` straight from where its installer put it in the
  shared games folder (`{GamesDir}`, any folder name); saves folder next to it; full screen and internal
  resolution from the Display tab. The Bonus DVD action is gone (it is outside the app folder).
- Saves of a game in the shared games folder are looked for next to its play program.

**0.3.6**
- Settings in tabs: General, Saves and achievements, Display, Import.
- Common display settings (Display tab): full screen and internal resolution (the game's own, 1080p,
  1440p or 2160p), applied when a game starts through the new `display` field of `executables.json`
  (command-line options and/or lines of the game's settings file). For now NeverDead, Tekken 6 and
  Bayonetta 3 (Witch Time). Per-game settings are prepared but not editable yet.
- NeverDead: saves and achievements folders; the resolution now comes from the Display tab.

**0.3.5**
- NeverDead (Neverdeth) plays in Playnite's language (Spanish, French, German or Italian when
  Playnite uses one of them) at twice the internal resolution (1440p).

**0.3.4**
- Notes in `executables.json`: Ocarina ReTuned hangs after Start Game with the game language in
  Spanish (USA ROM), and Astro Bot's US dump 01.007.000 crashes when a game loads (port issue #54;
  tested version 01.019.000).

**0.3.3**
- Bayonetta 3 (Witch Time) plays with `--play`, skipping the launcher's screens (they still open
  when the game isn't built or a newer release is out).

**0.3.2**
- Tekken 6 plays without its launcher: the engine starts directly in a borderless full screen
  window, in Playnite's language (the launcher, still under other actions as "Launcher", asks
  for the resolution every time and loops with another language). `executables.json`: `launch`,
  `borderless` and `{XboxLanguage}` for the play program.

**0.3.1**
- "Setup pending" tag on the games installed in Quiver that still have to be built or installed
  by their launcher or installer (never on apps uninstalled from Quiver), so they can be
  filtered; added and removed on every library update. `executables.json`: `setup.built`, a file
  or folder that only exists once the game is ready.
- Shared games folder `{GamesDir}` (`<Quiver>\games`) for games that can't be built inside their
  app's folder, and `hideConsole` for the play program.
- New or reviewed entries: Star Fox (SpaceAnimalsRecomp, played without its launcher), WipEout
  Omega Collection (`Play WipEout.exe`), Hyrule Warriors: Age of Imprisonment (fullscreen,
  without its launcher; Quiver lists it as Age of Calamity), Burnout 2, Dead or Alive 2
  Ultimate, Kameo, Astro Bot, Cadence of Hyrule, Hyrule Warriors: Definitive Edition, inFamous,
  Silent Hill: Book of Memories, Ratchet & Clank (OpenRAC), Tekken Tag Tournament 2 (Ultimate
  Edition), Wario Land: Shake It! and Bayonetta 3 (B3-Express).

**0.3.0**
- Play programs that need environment variables: the extension starts them itself (Crash of
  the Titans runs its MojoRecomp runtime directly, without the launcher window).
- `executables.json`: `environment` for the play program, `{AppDir}`/`{ExeDir}` and
  environment variables in arguments, wildcards in folder names.
- New entries: Crash of the Titans, Dino Crisis, GoldenEye 007: Reloaded, Gravity Rush 2,
  Gravity Rush Remastered, Knack, Parasite Eve II, Perfect Dark Zero Reinstated, SoulCalibur
  (Voldorium) and Turok: Evolution.
- Apps whose download is an installer (the game is installed or built into another folder):
  when Quiver updates one, a notification says the installed game is still the old one and
  opens its installer. `executables.json`: `setup` (`installer` / `builder`); marked: Tekken 6,
  Tekken Tag Tournament 2, Burnout Revenge, Dino Crisis, Perfect Dark Zero Reinstated, Street
  Fighter Alpha 3, WET, Xenoblade Chronicles X and both Crash of the Titans installers;
  `builder` (launchers that build the game from the disc): Mario Kart: Double Dash!! (Project
  Tandem), Soulcalibur II (RingOut), Ratchet & Clank: A Crack in Time, Resident Evil Outbreak,
  Bayonetta 3, Ocarina of Time 3D (ReTuned), Kirby Air Ride and Mario Kart DS. `setup` also
  records each installer's command line (`install`, `update`) and `notes`.
- Sidebar panel "Recomps: installers" (Desktop mode): every installed app with an installer or a
  launcher that builds the game, whether Quiver's download is newer than the installed game, its
  commands and notes; open the installer or the folder, and mark the setup as done. Apps whose
  update command needs nothing else (WET; Xenoblade Chronicles X once installed) are updated
  from there: after a confirmation the command runs in the background, one at a time, with its
  output in a log, the game shown as installing meanwhile and the progress on the sidebar icon.
  Installers that need the disc again (Tekken Tag Tournament 2, Tekken 6, Burnout Revenge) ask
  for it once and remember it while the file exists ("Forget files" clears it).
- Uninstalling an installer's app: Quiver removes only the app folder, so a notification says
  where its game still is when it was installed elsewhere (a play program chosen outside the app
  folder, or the installer's default folder: Dino Crisis, Perfect Dark Zero Reinstated).
- Experimental achievements export: also the ReXGlue ports' unlocks (`achievements\<title id>.toml`):
  Street Fighter III: 3rd Strike Online Edition (with the icons its ArcadeInfo.xml lists),
  Spider-Man: Edge of Time and GoldenEye 007 (XBLA). Names, descriptions, gamerscore and icons
  come from the game's own data (the XDBF in its `default.xex`, in Playnite's language when the
  game has it) when its program is not LZX-compressed (Spider-Man); otherwise they are exported
  as "Achievement N".
- "Update all Quiver apps": Quiver's `--update` stops after the first app it updates, so the
  extension watches its output, ends each run once that app is updated and starts it again
  until every update is done; the progress window says which app is updating, can be
  cancelled, and the notification lists the apps updated.
- Street Fighter Alpha 3 plays the game installed in `game\` (its installer is the Setup action).
- New entries (play program, saves, portable, achievements): Street Fighter III: 3rd Strike
  Online Edition (ReXGlue achievements file), Jet Set Radio Future, Resident Evil Code:
  Veronica X, Shadow the Hedgehog, Stunt Race FX, Wario World, Haunting Ground, Bomberman 64:
  The Second Attack!, Bloodborne (Lantern Engine), Resident Evil: The Umbrella Chronicles, and
  the saves of Virtua Fighter 2, Virtua Fighter 3 and Luigi's Mansion.

**0.2.0**
- Experimental achievements export for Playnite Achievements (setting off by default):
  Bloodborne's trophies as a CSV to import in that extension, from the game menu and
  rewritten when the game closes.
- `executables.json`: new `achievements` field (kind, unlock file, RetroAchievements game
  ID) for the apps reviewed so far.

**0.1.0** — first release.

## Repository layout

```
QuiverLibrary.sln
src/
  QuiverLibrary.Core/         Quiver logic (paths, library files, install rules, command line, saves, achievements); no Playnite dependency
  QuiverLibrary.Core.Tests/   xUnit tests for Core
  QuiverLibrary.Playnite/     The Playnite GameLibrary extension (extension.yaml, settings, controllers, localization)
```

## Building

Requires the .NET SDK (8 or newer); NuGet restores PlayniteSDK and the .NET Framework
4.6.2 reference assemblies, so Visual Studio isn't needed.

```
dotnet build QuiverLibrary.sln -c Release
dotnet test src/QuiverLibrary.Core.Tests -c Release
```

The extension is the content of `src/QuiverLibrary.Playnite/bin/Release`
(`QuiverLibrary.Playnite.dll`, `QuiverLibrary.Core.dll`, `extension.yaml`, `pluginicon.png`,
`Localization/`). Zip it and rename the `.zip` to `.pext`.

## License

[MIT](LICENSE).
