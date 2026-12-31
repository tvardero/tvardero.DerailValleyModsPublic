# tvardero.DerailValleyModsPublic

Repository for Derail Valley mods I made for public.

## Installation and usage

### US Signals

American style signals, controlled by [DV Signals](https://github.com/WhistleWiz/dv-signals). Early version: route signalling only,
no speed signalling yet.

1. Install [Unity Mod Manager](https://www.nexusmods.com/site/mods/21) for Derail Valley.
2. Install DV Signals 1.1.3 and what it requires.
3. Download `tvardero.USSignals-<version>.zip` from [Releases](https://github.com/tvardero/tvardero.DerailValleyModsPublic/releases).
4. Drop the zip onto the Mods tab of Unity Mod Manager.

The mod selects itself as the Custom Pack of DV Signals, unless another pack is selected there. It changes DV Signals only
while it is on and selected. The signals of a loaded world stay until the save is loaded again.

The mod's entry in the Unity Mod Manager window (Ctrl+F10) has a head style for mast signals and one for dwarfs: multi-chamber,
searchlight, colour position light (B&O) or semaphore. A third option picks the restricting aspect of the bottom head: lunar,
flashing red, flashing yellow or solid yellow. B&O signals ignore it and always use their lunar lamps. Press Save to apply.

A rulebook decides what the heads of a signal show for each indication. There is one so far, `test`, which is the table below.
To make your own, copy `Rulebooks/test.json` in the mod's folder under another name, edit it, restart the game and select it in
the options. A rulebook cannot add indications or heads. B&O signals do not use it.

- The file has a set for each signal type: `mast1`, `mast2`, `mast3`, `dwarf1`, `dwarf2`, by the number of heads. No signal has
  three heads yet, so `mast3` may be left out.
- A set has a row for every indication, with what each head shows from the top: `R` red, `Y` yellow, `G` green, `L` lunar, `O`
  off, `FR`, `FY`, `FG`, `FL` flashing, or `restricting` for the restricting aspect selected in the options.
- A set may have `whenRestrictingIs`, with rows that replace the others for one restricting aspect (`lunar`, `flashingRed`,
  `flashingYellow`, `solidYellow`).
- A `description` text is allowed in the file and in a set.

A signal's type is decided from its routes before the rulebook is looked at (with a yellow restricting aspect it has two heads).
Each head gets a lens, or semaphore roundel, for every colour it can then show. A semaphore arm also has the red one it rests
at, and shows off as level with the lamp out. A file with an error is not used: the options and the log say where the error is,
and signals show `test`.

A change of train length moves signals only when a save is loaded.

In a game with the [Multiplayer](https://www.nexusmods.com/derailvalley/mods/1070) mod, the host's rulebook, signal styles,
restricting aspect and train length apply to everyone. Players' own saved settings are left as they are. Only "Lamps cast light" is each
player's own choice. A player who does not have the host's rulebook file sees `test` instead, with a note in the options.
Files of the same name should be the same on every machine.

Each signal is built for the routes it actually has. Lenses (or semaphore roundels) that could never light are left out, B&O
signals get covers over them, and a head or marker lamp for a kind of route the signal does not have is not there. A dwarf also loses a top head
that would only show red, unless restricting is yellow.

Signals are placed by US practice, worked out from the track when a world loads:

- Switches closer together than a train length (an option, 200 m by default) form one interlocking, with signals only on the tracks that enter it.
- Every track is sorted into stations (yards, service tracks and the tracks around them), posts (groups of switches on the open
  line too close for a block between them), spurs, abandoned track and open line. The mainline is the open line and, inside a
  station, the fastest way from each line that enters it to each neighbouring station beyond it and to each passenger platform.
- Yard tracks that join into one lead share a signal on it. Where a ladder runs straight into the mainline, and in yards that
  trains depart from, each track has its own. A mainline through a station counts as the lead only where four or more tracks
  join into it and it is shorter than 300 m. Yard tracks that lead only to more sidings have none. A service area has a signal
  only where it is left, a spur only at its exit, and abandoned track none. Buffer ends have none.
- A yard's through track of 100 m or more is signalled at both ends, and so is a road of 300 m or more through a station.
- A switch area behind a single lead, with up to 8 switches, is hand-thrown and only the lead is signalled.
- Signals stand on the right, clear of the neighbouring track.
- The mainline, a yard's through tracks and the long roads through a station have masts, everything else has dwarfs. Where no
  mast fits, a dwarf is used.
- Pointing at a signal shows its id: station or post, track and the direction its trains run, such as "HB E1 east".
- There are no intermediate block signals yet.

The `test` rulebook:

| Indication          | Top head (straight) | Bottom head (diverging) |
|---------------------|---------------------|-------------------------|
| Clear               | green               | red                     |
| Approach            | yellow              | red                     |
| Diverging clear     | red                 | green                   |
| Diverging approach  | red                 | yellow                  |
| Restricting         | red                 | as selected             |
| Stop                | red                 | red                     |

Masts and dwarfs follow the same rules. A signal into an occupied block stays at stop until you reserve its route with the comms
radio (signal reserving mode of DV Signals). It then shows restricting until the reservation runs out.

With restricting set to solid yellow, the bottom head flashes for diverging clear and diverging approach. With either yellow, a
signal that would have one head gets a second, bottom one for restricting.

The "Debug" section of the options has "Dump signal placement". It writes every signal of the loaded world, and every place that
got none with the reason, to `SignalDump.json` in the mod's folder. Pointing at a signal shows its name, the same one as in that file.

## Contributing

### Build

```bash
dotnet tool restore
dotnet cake                      # packs dist/tvardero.USSignals-<version>.zip
```

No game files are needed to compile. The first build downloads DV Signals from its GitHub release. Models are generated by `tools/models/export.py`, the hover images by
`tools/icons/render.py`.

### Release

Run the "Release US Signals" workflow from the Actions tab and enter the version. It publishes a GitHub release and updates `repository.json`,
which Unity Mod Manager reads to check for updates.

### SDK and language version

You can use latest available .NET SDK (.NET 11 for example) and latest available language version to build the mod. Building for `net48` /
`netstandard2.0` is possible using the newest SDK. Missing language features in .NET Framework 4.8 from newest language versions are polyfilled with
`PolySharp` package.

### Code style

Please reformat all your changes before creating a pull request. If you are using JetBrains Rider / ReSharper, use profile "Full without reorder" or
"Full with reorder". Its nearly the same as default "Built-in: Reformat Code", but with some minor adjustments.

If you are not JetBrains Rider IDE, nor do you have ReSharper plugin installed in your Visual Studio / VS Code, please do - they are FREE (for
non-commercial use). If you are still unable or unwilling to use JetBrains Rider / ReSharper - please notify repository maintainer (me), I'll format
your code for you in your pull request (expect new commits).

`.editorconfig` is not provided in this repository, auto-formatting is done using JetBrains products.

### JetBrains Annotations

Unity Editor ships its own older version of `JetBrains.Annotations` package inside their own assemblies. That package version is missing new
annotations and analyzers. Unfortunately referencing newer nuget package of `JetBrains.Annotations` does not help and results in namespace collision.

Newer version of `JetBrains.Annotations` package is available at `tvardero.JetBrains.Annotations` and should be used by default instead of
`JetBrains.Annotations`. DotSettings file is already configured to respect that, so nothing to be done from your end if you are using JetBrains
Rider / ReSharper.

### AI usage

I don't mind, but! Be really, REALLY careful using AI. [Learn how to prompt well and efficient](https://www.aicodex.to/learn/claude). Review results.
Review results again.

This repository is configured to be used with Claude Code (CLAUDE.md file, settings.json, mcp servers). Other AI agents - I personally have no
experience with, and right now I don't plan to learn them and configure for this repo.