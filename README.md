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
searchlight, colour position light (B&O), semaphore, position light (PRR) or colour position light (PRR). Press Save to apply.

Two signs are placed from the track layout. A yard limit sign stands on every line from the open line into a station with
yards, beside the entry signal, or before the first switch where there is none. A track end sign stands in the middle of the track
before every dead end, just in front of its buffer stop where there is one, except at the far ends of turntable stalls.

A rulebook decides what the heads of a signal show for each indication. There is one so far, `test`, which is the table below.
To make your own, copy `Rulebooks/test.json` in the mod's folder to another file, change its `name`, edit it, restart the game and select it in
the options. A rulebook cannot add aspect names or heads. B&O signals have their own files, described below.

- `name` is what the options list the rulebook as. No two files may have the same one.
- The file is JSON with `//` comments.
- `signalType` says which aspect names the file has:
  - `route`: `Stop`, `Clear`, `Approach`, `DivergingClear`, `DivergingApproach`, `ApproachDiverging`,
    `DivergingApproachDiverging`, `Restricting`. Only `Stop` is required: the rows a model has decide where it is used.
  - `none`: `Stop`, `Clear`, `Approach`, `Restricting`. A diverging route shows plain clear or approach.
  - `speed`: not available yet. The file is checked, but signals show `test`. The names are an aspect matrix written flat:
    the speed at this signal (nothing for normal, `Limited`, `Medium` or `Slow`), then what the next signal calls for
    (`Clear`, `ApproachLimited`, `ApproachMedium`, `ApproachSlow`, `ApproachRestricting`, or `Approach` when it is at stop),
    such as `MediumApproachMedium`. Then there are `Restricting` and `Stop`. Only `Stop` is required.

    ```json
    "controlPoint": {
      "mast2": {
        "Clear": ["G", "R"],
        "Approach": ["Y", "R"],
        "MediumClear": ["R", "G"],
        "MediumApproach": ["R", "Y"],
        "Restricting": ["R", "L"],
        "Stop": ["R", "R"]
      }
    }
    ```

- Signal models are grouped by the role of the signal, then by model, then aspect name, such as
  `controlPoint.mast1.Approach`. `controlPoint` holds the signals at switches: `mast1`, `mast2`, `mast3`, `dwarf1`, `dwarf2`,
  by the number of heads. It needs at least one mast and one dwarf. The group `abs`
  (intermediate signals) is reserved: its contents are not read yet, and no such signals are built.
- `distant` holds the distant signals: `mast1`, `mast2`, `mast3`. A rulebook without it has none. Their aspects say what the
  next signal shows: `ApproachClear`, `ApproachDiverging`, `ApproachRestricting` and `Approach`, which every model needs. A
  next signal at clear or approach is `ApproachClear`, at a diverging aspect `ApproachDiverging`, and at stop `Approach`. A
  distant never shows stop and ends no block. A D plate below its head marks it.
- `signalPlacementVariables` holds the numbers that decide where signals stand. Lengths and distances are in metres. A missing
  one has the value in brackets, and a change needs a save reload. A distant stands `maxDistantDistance` before its signal, or
  closer where the signal before leaves less room, down to `minDistantDistance`; otherwise there is none. It stands on the open
  line, and only where a train has no other way to the signal.
  - `trainLength` (200): Track between two switches shorter than this cannot hold a train, so it gets no signals.
  - `maxDistantDistance` (800): How far before its signal a distant stands, if there is room.
  - `minDistantDistance` (400): The closest a distant may move to its signal where there is less room.
  - `distantSwitchGap` (100): Track kept between a distant and the switch behind which the signal before it stands.
  - `signalOffset` (2): How far to the side of its track a signal stands.
  - `facingSwitchGap` (12): How near the signal may stand to a switch it guards on the single track side.
  - `trailingSwitchGap` (8): The same on the side of a leg.
  - `signalSearchLength` (250): How much farther than that a clear place for a signal is looked for.
  - `crossingReach` (200): A signal stands behind every rail crossing within this of where it would be, seen from the trains it holds, and behind the next one within this of that, so that no train waits on a crossing or between two.
  - `sharedLeadLength` (40): A lead shorter than this cannot serve all the tracks behind it with one signal.
  - `yardLeadLength` (34): The same for the lead out of a yard, which can be shorter.
  - `departureLeadLength` (250): The same for yards with passenger platforms, and yards with outbound tracks that run through to the mainline. Trains depart from those, so only a long lead takes the signals off the tracks.
  - `runTrackLength` (300): A road through a station at least this long between two switches is a run track, signalled at both ends.
  - `sharedLeadTracks` (4): Where this many numbered tracks join, their lead takes the signal even if it is a mainline through the station.
  - `handThrownSwitches` (8): A part of the railway behind a single lead with at most this many switches is hand-thrown.
  - `passthroughLength` (100): A "--" track shorter than this is a piece of a ladder, not a passthrough track.
  - `ladderReach` (600): A yard's ladder is no farther than this from the end of its passthrough track.
  - `trackClearance` (3.8): How far the track beside a signal's own must be from the place where the signal stands.
  - `tightTrackClearance` (3.2): Some yard tracks are closer together than the usual clearance.
  - `squeezedTrackClearance` (2.9): The last resort for a dwarf between the closest yard tracks.
  - `mastClearance` (2.3): How far a mast must stand from the other tracks.
  - `dwarfClearance` (1.8): The same for a dwarf.
  - `mastExtraDistance` (30): In a yard, a mast that would have to stand this much farther back than a dwarf gives way to the dwarf.
- A set has a row for each aspect name, with what each head shows from the top: `R` red, `Y` yellow, `G` green, `L` lunar, `O`
  off, `FR`, `FY`, `FG`, `FL` flashing.
- A row may instead name another aspect of the same set, which the signal then shows: `"SlowApproachMedium": "SlowApproachSlow"`.
  That one may again name another. Such a row counts when a model is picked. A name the set does not have, or names that only
  lead back to each other, are errors. This works in the B&O files too.

A signal is built as the first mast, or dwarf, in the file that has a row for every aspect it can show. Which aspects those
are comes from the track, and whether a mast or a dwarf stands there from placement. If no model fits, the options and the log
report the aspect set that was not found, and the signal stays at stop. It shows restricting while the route through it is
reserved, if a model has a `Restricting` row (it is then built as the first one), and never anything better.
Each head gets a lens, or semaphore roundel, for every colour it can then show, and always a red one. A head that is then only a
steady red is left off: the bottom head of a mast, and then the one above it if that is the same, or the top head of a dwarf.
One head always stays. A semaphore shows off as level with the lamp out. A file with an error is not used: the options and the log say where the error is,
and signals show `test`.

In a game with the [Multiplayer](https://www.nexusmods.com/derailvalley/mods/1070) mod, the host's rulebook, with its
`signalPlacementVariables`, and signal styles apply to everyone. Players' own saved settings are left as they are. Only "Lamps cast light" is each
player's own choice. A player who does not have the host's rulebook file sees `test` instead, with a note in the options.
Rulebooks with the same name should be the same on every machine.

B&O signals take their aspects from `Rulebooks/BnOStyleHeads`, which is not in the options. The `signalType` of the chosen
rulebook decides the file: `BnOStyleHeads-RouteSignalling.json` or `BnOStyleHeads-NoneSignalling.json`. A row is the light of the main head (the
letters above), then the marker lamps that are lit: `T` above or `B` below the head, `L` left, `M` middle, `R` right (the right
lamps are yellow, the others lunar), such as `["G", "TM"]`. These files need every row of their signalling type, for both `mast`
and `dwarf`. A change takes a game restart. A file with an error is not used, and the options say where the error is.

PRR signals, in both forms, take their aspects from `Rulebooks/PRRStyleHeads`, picked by `signalType` the same way. These are
written like any rulebook and may give any head any light (there is no `mast3` in them now, but one would work), with `mast1`, `mast2`, `dwarf1` (the small "pot" dwarf) and `dwarf2` (two sets of lamps on a
backboard). On a head, `R` is the level lamps (on a lower head the centre lamp), `Y` the "/" lamps, `G` the upright ones and `L`
the "\\" ones. Position light lamps are amber on masts and white on dwarfs. In colour position
form `dwarf1` is all white too, and `dwarf2` has a red stop pair.

Each signal is built for the routes it actually has. Lenses (or semaphore roundels) that could never light are left out, B&O
signals get covers over them, and a head or marker lamp for a kind of route the signal does not have is not there. Only signals at
stations, and in front of them (a route reaches station tracks before the next signal), can show restricting. The others have no lens for it and stay at stop while their block is occupied, reserved or not.

Signals are placed by US practice, worked out from the track when a world loads:

- Switches closer together than a train length (the rulebook's `trainLength`, 200 m by default) form one interlocking, with signals only on the tracks that enter it.
- Every track is sorted into stations (yards, service tracks and the tracks around them), posts (groups of switches on the open
  line too close for a block between them), spurs, abandoned track and open line. The mainline is the open line and, inside a
  station, the fastest ways from its passenger platforms and passthrough tracks (named "--", with a way out from both ends) to
  every line that leaves it. A station with neither has the fastest way from each line that enters it to each neighbouring
  station beyond it. A yard track on the mainline counts as a passthrough track and has masts where its yard has signals.
- Each station's tracks are sorted into the mainline, yards the mainline runs through, and the rest. The mainline runs through
  a yard that has a passenger platform, or has a passthrough track or a track on the mainline and does not head into a dead end
  (some track of it leads to the mainline from both ends). A yards need the platform. A passthrough track belongs to the yard
  whose ladder it joins.
- A yard the mainline runs through has signals on its tracks and ladder. Every other yard and every service area has none
  inside and none facing in: only one on each way out, at the last place before the mainline that all trains from a track pass.
- In a yard with signals, tracks that join into one lead share a signal on it. Where a ladder runs straight into the mainline,
  and in yards that trains depart from, each track has its own. A mainline through a station counts as the lead only where four
  or more tracks join into it and it is shorter than 300 m. Tracks that lead only to more sidings have none.
- A station that hangs off a junction by a single line under 300 m, cut off from all other stations, has a signal out on
  that line and one into the station, and no others, unless the game gives it a passenger platform. A station at the end of a
  branch line is signalled like any other.
- Spurs and abandoned track have no signals, not even at their exits. Buffer ends have none.
- A signalled yard's through track of 100 m or more is signalled at both ends, and so is a road of 300 m or more through a
  station.
- A switch area behind a single lead, with up to 8 switches, is hand-thrown and only the lead is signalled.
- Signals stand on the right, clear of the neighbouring track.
- A signal stands before a rail crossing, never past it or between two close together, so that its block holds them. Crossings
  at different heights are bridges and do not count. Where there is no room between a crossing and the switch,
  the signal goes behind the switch. A signal with a crossing between it and its switch shows stop while a train is on the
  crossed track.
- The mainline and a yard's through tracks have masts, and so has the exit from a passenger platform (a track named
  "-LP"). With the Passenger Jobs mod, its platforms count too, rural stations included (read from the mod's station list, so
  updates and custom stations carry over). In multiplayer the host's list counts for everyone. Everything else has dwarfs. Where no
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
| Approach diverging  | yellow              | green                   |
| Diverging approach diverging | yellow     | yellow                  |
| Restricting         | red                 | lunar                   |
| Stop                | red                 | red                     |

Masts and dwarfs follow the same rules. A station signal into an occupied block stays at stop until you reserve its route with the comms
radio (signal reserving mode of DV Signals). It then shows restricting until the reservation runs out.

Approach diverging and diverging approach diverging tell that the next signal is set for a diverging route. `test` has no
one head lights for them or for diverging routes, so such signals get two heads. B&O shows them with its left marker lamps. A signal with one head shows
restricting on it.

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