# Adding a rulebook

A rulebook is a JSON file that says what the heads of a signal show for each indication. It applies to multi-chamber,
searchlight and semaphore signals. [B&O](Rulebook-BnO.md) and [PRR](Rulebook-PRR.md) signals have [their own files](#bo-and-prr-files).

No build or programming is needed. A rulebook cannot add aspect names or heads.

1. Open `Mods/tvardero.USSignals/Rulebooks` in the game's folder.
2. Copy `test.json` to a new file, such as `my-rules.json`.
3. Change `name` in it. No two files may have the same name.
4. Edit the rows.
5. Restart the game, then select the rulebook in the mod's options (Ctrl+F10) and press Save.

## Example

A small but complete rulebook. `//` comments are allowed.

```json
{
  "name": "my-rules",
  "signalType": "route",
  "signalPlacementVariables": {
    "trainLength": 300
  },
  "controlPoint": {
    "mast1": {
      "Stop": ["R"],
      "Clear": ["G"],
      "Approach": ["Y"]
    },
    "mast2": {
      "Stop": ["R", "R"],
      "Clear": ["G", "R"],
      "Approach": ["Y", "R"],
      "ApproachDiverging": ["Y", "G"],
      "DivergingClear": ["R", "G"],
      "DivergingApproach": ["R", "Y"],
      "DivergingApproachDiverging": "DivergingApproach",
      "Restricting": ["R", "FR"]
    },
    "dwarf1": {
      "Stop": ["R"],
      "Clear": ["G"],
      "Approach": ["Y"],
      "Restricting": ["FR"]
    },
    "dwarf2": {
      "Stop": ["R", "R"],
      "Clear": ["G", "R"],
      "Approach": ["Y", "R"],
      "ApproachDiverging": ["Y", "G"],
      "DivergingClear": ["R", "G"],
      "DivergingApproach": ["R", "Y"],
      "DivergingApproachDiverging": "DivergingApproach",
      "Restricting": ["R", "FR"]
    }
  },
  "distant": {
    "mast1": {
      "ApproachClear": ["G"],
      "ApproachDiverging": ["FY"],
      "ApproachRestricting": "Approach",
      "Approach": ["Y"]
    }
  }
}
```

## File format

An unknown name anywhere in the file is an error.

| Top level | |
|---|---|
| `name` | Required. What the options list the rulebook as. |
| `signalType` | Required. `route`, `none` or `speed`. |
| `controlPoint` | Required. The signals at switches. |
| `distant` | Optional. Without it there are no distant signals. |
| `signalPlacementVariables` | Optional. [Where signals stand](#placement-variables). |
| `abs` | Reserved for intermediate signals. Not read yet. |

### Signalling types

| `signalType` | Rows of a `controlPoint` set | Rows of a `distant` set |
|---|---|---|
| `route` | `Stop`, `Clear`, `Approach`, `DivergingClear`, `DivergingApproach`, `ApproachDiverging`, `DivergingApproachDiverging`, `Restricting` | `ApproachClear`, `ApproachDiverging`, `ApproachRestricting`, `Approach` |
| `none` | `Stop`, `Clear`, `Approach`, `Restricting` | `ApproachClear`, `ApproachRestricting`, `Approach` |

With `none`, a diverging route shows plain clear or approach.

`speed` is not available yet: the file is checked, but signals show `test`. Its row names are an aspect matrix written flat: the
speed at this signal (nothing for normal, `Limited`, `Medium` or `Slow`), then what the next signal calls for (`Clear`,
`ApproachLimited`, `ApproachMedium`, `ApproachSlow`, `ApproachRestricting`, or `Approach` when it is at stop), such as
`MediumApproachMedium`. Then there are `Restricting` and `Stop`. Only `Stop` is required.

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

### Models

`controlPoint` holds `mast1`, `mast2`, `mast3`, `dwarf1` and `dwarf2`, the number being the count of heads. At least one mast
and one dwarf are needed. `distant` holds `mast1`, `mast2` and `mast3`.

Every `controlPoint` set needs `Stop`, and every `distant` set needs `Approach`. The other rows a model has decide where it is
used. Sets are reached by group, model and aspect name, such as `controlPoint.mast1.Approach`. The `abs` group is reserved for
intermediate signals: its contents are not read, and no such signals are built.

A distant's rows say what the next signal shows. A next signal at clear or approach is `ApproachClear`, at a diverging aspect
`ApproachDiverging`, and at stop `Approach`. A distant never shows stop and ends no block. A D plate below its head marks it.

### Lights

A row lists what each head shows, from the top, with exactly one entry per head.

| Code | Light |
|---|---|
| `R`, `Y`, `G`, `L` | Red, yellow, green, lunar |
| `FR`, `FY`, `FG`, `FL` | The same, flashing |
| `O` | Off. A semaphore arm is level with the lamp out. |

A row may instead name another row of the same set, which the signal then shows:
`"DivergingApproachDiverging": "DivergingApproach"`. That one may again name another. Such a row counts when a model is picked. A
name the set does not have, or names that only lead back to each other, are errors. This works in the B&O files too.

## How a model is picked

A signal is built as the first mast, or dwarf, in the file that has a row for every aspect it can ever show. So the order of
models matters, and leaving a row out sends signals that need it to a later model. In the example, a mast that can show
restricting becomes `mast2`, as `mast1` has no `Restricting` row.

Which aspects a signal can show comes from the track, and whether a mast or a dwarf stands there from
[placement](Signal-placement.md). Each head gets a lens, or semaphore roundel, for every colour it can then show, and always a
red one. A distant is the exception: it has no red unless its rows show it.

A head that would only ever show a steady red is then left off: the bottom head of a mast, and then the one above it if that is
the same, or the top head of a dwarf. One head always stays.

If no model fits, the options and the log report the missing aspect set, and the signal stays at stop. It shows restricting
while the route through it is reserved, if a model has a `Restricting` row (it is then built as the first one), and never
anything better.

## Errors

A file with an error is not used, and signals show `test`. The mod's options and the log give the line and the problem.

## Placement variables

Lengths and distances are in metres. A missing one has its default. Changes apply when a save is loaded. The rules they belong
to are in [Where signals stand](Signal-placement.md).

A distant stands `maxDistantDistance` before its signal, or closer where the signal before leaves less room, down to
`minDistantDistance`; otherwise there is none. It stands on the open line, and only where a train has no other way to the
signal.

| Name | Default | Meaning |
|---|---|---|
| `trainLength` | 200 | Track between two switches shorter than this cannot hold a train, so it gets no signals. |
| `maxDistantDistance` | 800 | How far before its signal a distant stands, if there is room. |
| `minDistantDistance` | 400 | The closest a distant may move to its signal where there is less room. |
| `distantSwitchGap` | 100 | Track kept between a distant and the switch behind which the signal before it stands. |
| `signalOffset` | 2 | How far to the side of its track a signal stands. |
| `facingSwitchGap` | 12 | How near the signal may stand to a switch it guards on the single track side. |
| `trailingSwitchGap` | 8 | The same on the side of a leg. |
| `signalSearchLength` | 250 | How much farther than that a clear place for a signal is looked for. |
| `crossingReach` | 200 | A signal stands behind every rail crossing within this of where it would be, seen from the trains it holds, and behind the next one within this of that, so that no train waits on a crossing or between two. |
| `sharedLeadLength` | 40 | A lead shorter than this cannot serve all the tracks behind it with one signal. |
| `yardLeadLength` | 34 | The same for the lead out of a yard, which can be shorter. |
| `departureLeadLength` | 250 | The same for yards with passenger platforms, and yards with outbound tracks that run through to the mainline. Trains depart from those, so only a long lead takes the signals off the tracks. |
| `runTrackLength` | 300 | A road through a station at least this long between two switches is a run track, signalled at both ends. |
| `sharedLeadTracks` | 4 | Where this many numbered tracks join, their lead takes the signal even if it is a mainline through the station. |
| `handThrownSwitches` | 8 | A part of the railway behind a single lead with at most this many switches is hand-thrown. |
| `passthroughLength` | 100 | A "--" track shorter than this is a piece of a ladder, not a passthrough track. |
| `ladderReach` | 600 | A yard's ladder is no farther than this from the end of its passthrough track. |
| `trackClearance` | 3.8 | How far the track beside a signal's own must be from the place where the signal stands. |
| `tightTrackClearance` | 3.2 | Some yard tracks are closer together than the usual clearance. |
| `squeezedTrackClearance` | 2.9 | The last resort for a dwarf between the closest yard tracks. |
| `squeezedSignalOffset` | 1.75 | How far to the side a dwarf stands where there is no room at `signalOffset`, and its clearance then. |
| `mastClearance` | 2.3 | How far a mast must stand from the other tracks. |
| `dwarfClearance` | 1.8 | The same for a dwarf. |
| `mastExtraDistance` | 30 | In a yard, a mast that would have to stand this much farther back than a dwarf gives way to the dwarf. |

## B&O and PRR files

These are in `Rulebooks/BnOStyleHeads` and `Rulebooks/PRRStyleHeads`, two files each, for `route` and `none`. They are not listed
in the options: the `signalType` of the selected rulebook picks one. To change their aspects, edit the file and restart the game.
A file with an error is replaced by the built-in one, and the options say where the error is.

PRR files are written like any rulebook and may give any head any light. Their models are `mast1`, `mast2`, `dwarf1` (the small
"pot" dwarf) and `dwarf2` (two sets of lamps on a backboard). There is no `mast3` in them now, but one would work. On a head, `R` is the level lamps (on a lower head the centre lamp alone, which the shipped sets do not use), `Y` the "/" lamps,
`G` the upright ones and `L` the "\\" ones.

B&O files have one `mast` and one `dwarf` set, and a `distant` one with `mast`. Every row of the signalling type is required. A
row is the light of the main head, then the lit marker lamps: `T` above or `B` below the head, then `L`, `M` or `R`, such as
`["G", "TM"]`. `O` means no marker lamp is lit, the same as leaving the lamps out. The right marker lamps are yellow, the others lunar.

## Multiplayer

The host's rulebook applies to everyone, and a player who does not have the file sees `test`. Rulebooks with the same name should
be the same on every machine. See [Using the mod](Using-the-mod.md#multiplayer).

## Shipping a rulebook with the mod

Put the file in `src/tvardero.USSignals/Assets/Rulebooks` of the repository. `dotnet cake` packs it into the mod's zip. Add a
page for it to `docs/` and link it from `docs/Home.md` and `docs/_Sidebar.md`.
