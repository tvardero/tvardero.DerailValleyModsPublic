# Adding a rulebook

A rulebook is a JSON file that says what the heads of a signal show for each indication. It applies to multi-chamber,
searchlight and semaphore signals. [B&O](Rulebook-BnO.md) and [PRR](Rulebook-PRR.md) signals have [their own files](#bo-and-prr-files).

No build or programming is needed. A rulebook cannot add aspect names or heads.

1. Open `Mods/tvardero.USSignals/Rulebooks` in the game's folder.
2. Copy `test.json`, the file of `Default - route signalling`, to a new file, such as `my-rules.json`.
3. Change `name` in it. No two files may have the same name.
4. Edit the rows.
5. Restart the game, then select the rulebook in the mod's options (Ctrl+F10) and press Save.

To add a file that is somewhere else, press Add in the options and pick it. It is checked, copied into the folder and can be
selected without a restart. Open folder there shows the folder. Under Proton on Linux both are Wine's own windows, where `Z:`
is the root of your disk.

## Example

A small but complete rulebook. `//` comments are allowed.

```json
{
  "name": "my-rules",
  "signalType": "route",
  "signalPlacementVariables": {
    "trainLength": 400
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
| `abs` | Optional. Intermediate block signals. Without it there are none. |

### Signalling types

| `signalType` | Rows of a `controlPoint` set | Rows of a `distant` set |
|---|---|---|
| `route` | `Stop`, `Clear`, `Approach`, `DivergingClear`, `DivergingApproach`, `ApproachDiverging`, `AdvanceApproachDiverging`, `DivergingApproachDiverging`, `ApproachRestricting`, `AdvanceApproachRestricting`, `DivergingApproachRestricting`, `Restricting` | `ApproachClear`, `ApproachDiverging`, `ApproachRestricting`, `Approach` |
| `none` | `Stop`, `Clear`, `Approach`, `Restricting` | `ApproachClear`, `ApproachRestricting`, `Approach` |

With `none`, a diverging route shows plain clear or approach.

`speed` is not available yet: the file is checked, but signals show `Default - route signalling`. Its row names are an aspect matrix written flat: the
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

`controlPoint` holds `mast1`, `mast2`, `mast3`, `dwarf1`, `dwarf2` and `dwarf3`, the number being the count of heads. At least one mast
and one dwarf are needed. `distant` and `abs` hold `mast1`, `mast2` and `mast3`.

An `abs` set needs `Clear`, `Approach` and `StopAndProceed`, and with `absStates` 4 `AdvanceApproach`. With `route` it may have
`ApproachDiverging`, shown by the last intermediate signal before a diverging route; without it that signal shows approach. The
names for `speed` are `ApproachLimited`, `ApproachMedium` and `ApproachSlow` in its place. With `route` it may also have
`ApproachRestricting` and `AdvanceApproachRestricting`.

`AdvanceApproachDiverging` is shown by a `controlPoint` or `abs` signal on a straight route whose next signal shows approach
diverging. It is optional: without it the signal shows `Clear`.

These are optional too, and none of them moves a signal to a model with more heads when no model has it:

| Row | Shown when | Without it |
|---|---|---|
| `ApproachRestricting` | straight route, next signal at restricting | `Approach` |
| `DivergingApproachRestricting` | diverging route, next signal at restricting | `DivergingApproach` |
| `AdvanceApproachRestricting` | straight route, next signal shows `ApproachRestricting` | `Clear`; on an `abs` signal with `absStates` 4, `AdvanceApproach` |

A `controlPoint` set may have `AdvanceApproach`, shown in front of a line with intermediate signals with `absStates` 4. Without
it the signal shows `Approach` then.

Every `controlPoint` set needs `Stop`, and every `distant` set needs `Approach`. The other rows a model has decide where it is
used. Sets are reached by group, model and aspect name, such as `controlPoint.mast1.Approach`.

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

On semaphores, a head that stays but can only ever show red has no arm, just a red lamp.

If no model fits, the options and the log report the missing aspect set, and the signal stays at stop. It shows restricting
while the route through it is reserved, if a model has a `Restricting` row (it is then built as the first one), and never
anything better.

## Errors

A file with an error is not used, and signals show `Default - route signalling`. The mod's options and the log give the line and the problem.

## Placement variables

Lengths and distances are in metres. A missing one has its default. Changes apply when a save is loaded. The rules they belong
to are in [Where signals stand](Signal-placement.md).

How these decide blocks, distants and intermediate signals is in
[Where signals stand](Signal-placement.md#blocks-distants-and-intermediate-signals).

| Name | Default | Meaning |
|---|---|---|
| `trainLength` | 300 | A block at least this long fits a train, which can stop before the next signal. |
| `locoLength` | 25 | A yard block at least this long fits a locomotive. |
| `minBlockLength` | 600 | The braking distance of a train. |
| `trainWidth` | 3.5 | The width of the room a train takes, loads included. |
| `passthroughLength` | 100 | A "--" track shorter than this is a piece of a ladder, not a passthrough track. |
| `mastOffset` | 0.1 | From the side of a train to the near edge of a mast. |
| `dwarfOffset` | 0.1 | The same for a dwarf. |
| `mastWidth` | 0.61 | The width of a mast with its head. |
| `dwarfWidth` | 0.23 | The width of a dwarf. |
| `maxDistantDistance` | 600 | How far before its signal a distant stands, if there is room. |
| `minDistantDistance` | 200 | The closest a distant may be to its signal, and to any signal behind it. |
| `absStates` | 3 | 3 or 4 state block signalling. |

Names that earlier versions had, such as `signalOffset` or `trackClearance`, are accepted and do nothing.

## B&O and PRR files

These are in `Rulebooks/BnOStyleHeads` and `Rulebooks/PRRStyleHeads`, two files each, for `route` and `none`. They are not listed
in the options: the `signalType` of the selected rulebook picks one. To change their aspects, edit the file and restart the game.
A file with an error is replaced by the built-in one, and the options say where the error is.

PRR files are written like any rulebook and may give any head any light. Their models are `mast1`, `mast2`, `dwarf1` (the small
"pot" dwarf) and `dwarf2` (two sets of lamps on a backboard). There is no `mast3` in them now, but one would work; `dwarf3` is not allowed. On a head, `R` is the level lamps (on a lower head the centre lamp alone, which the shipped sets do not use), `Y` the "/" lamps,
`G` the upright ones and `L` the "\\" ones.

B&O files have one `mast` and one `dwarf` set, and a `distant` one with `mast`. Every row of the signalling type is required. A
row is the light of the main head, then the lit marker lamps: `T` above or `B` below the head, then `L`, `M` or `R`, such as
`["G", "TM"]`. `O` means no marker lamp is lit, the same as leaving the lamps out. The right marker lamps are yellow, the others lunar.

## Multiplayer

The host's rulebook applies to everyone, and a player who does not have the file sees `Default - route signalling`. Rulebooks with the same name should
be the same on every machine. See [Using the mod](Using-the-mod.md#multiplayer).

## Shipping a rulebook with the mod

Put the file in `src/tvardero.USSignals/Assets/Rulebooks` of the repository. `dotnet cake` packs it into the mod's zip. Add a
page for it to `docs/` and link it from `docs/Home.md` and `docs/_Sidebar.md`.
