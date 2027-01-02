# Where signals stand

Signals are placed from the track when a world loads. The distances and lengths below are the defaults: you can
change them with the [placement variables](#placement-variables).

## Station map

Every track is sorted into stations (yards, service tracks and the tracks around them), posts (groups of switches on the open
line too close for a block between them), spurs, abandoned track and open line.

The mainline is the open line, the posts, passenger platform tracks (with Passenger Jobs, its platforms too) and passthrough
tracks (named "--", 130 m or longer). In a station it also has every way from one station entry to another, and the shortest
ways that join its platforms and passthrough tracks to the entries.

## Outside stations

- Spurs have no signals, neither inside nor on their exit to the mainline.
- A signal stands before every post entry.
- A post road at least a train long (300 m) has a signal at both of its ends.
- A signal stands at every station entry.
- An entry signal with less than 600 m of track before it is left out, as is a signal inside a post with less than 300 m.

## Inside stations

- Every segment of 130 m or more of a mainline named yard or passthrough track, cut by switches and rail crossings, has a
  signal at both ends.
- Switches on the mainline are signalled, except a station's entry switches and yard switches. So are exits from other tracks
  onto the mainline.
- Rail crossings are signalled on both tracks, from both sides.
- A mainline signal with less than a train length of track before it is left out, on a named yard or passthrough track with
  less than a passthrough length (130 m). Off the mainline a signal moves back until a locomotive length (25 m) is clear behind it.
- Of two signals for one direction within 10 m, one is left out.

## Clearance before a switch

A signal stands at least `minJunctionClearance` (1.5 m) before the switch ahead of it, measured along the track. This counts
from the single-track side as from a leg. Where a train needs more room to be clear of other tracks, the farther place wins.

## One signal on a stretch of track

Inside and outside stations, a signal with another for the same direction behind it on the track is left out: no switch
between the two (rail crossings do not count) and within the length the signal's own check looks at: 130 m on named yard and
passthrough tracks inside stations, a train length (300 m) for other mainline signals there and signals inside posts, a locomotive length (25 m) off the mainline, and the minimal block
(600 m) for the other signals outside stations.

## Mast or dwarf

- Signals outside stations are masts.
- In a station, signals off the mainline are dwarfs.
- A mainline signal is a dwarf only where a mast has no room, and either the track behind it leads to a dead end or trains run
  at 59 km/h or less up to the next signal.

A dwarf has as many heads as its routes need:

<img src="images/render_dwarf_heads.png" width="400" alt="Dwarfs with one, two and three heads">

## Position

- A signal stands to the right of its track, beside the room of its train (3.4 m wide): a mast 0.2 m from it, a dwarf 0.05 m.
- It stands at the first place, going back from what it protects, where its train and the signal are clear of other tracks.
- A station signal that is not clear within 30 m of where its train is has no room. It stands there anyway.
- A style whose mast head is wider than 0.61 m keeps the distance it was made for, and can reach closer to the next track.
- In a tunnel a mast signal has no mast: it is built of dwarf heads, three of them if need be (PRR has no tunnel signal of three heads and keeps its mast), which show what the mast
  would, on a bracket on the wall at half the height of the mast's heads, 2.15 m from the middle of the track in every style. Tunnels are found
  once the player is within 300 m. Dwarfs stay on the ground.

A mast signal in a tunnel, front and side (the wall is a stand-in):

<img src="images/tunnel.png" width="500" alt="A two head signal on a tunnel wall bracket">

## What DV Signals can show

- DV Signals knows one signal on each side of a switch. Where two stand in a row before one switch, the farther one shows
  what the route beyond the switch allows, and does not see a train standing between the two on the same track. The signals
  behind it look past it to the nearer one.
- A signal with a rail crossing or more track between it and its switch shows stop while a train is there.

## Blocks, distants and intermediate signals

A stretch of open line before a signal, up to the signal before it, a junction or a station, is divided into blocks for the
trains running towards that signal. The first and the last block are at least `minBlockLength` (600 m) long. Those between are
at least as long with three state block signalling, or half as long with four state (the rulebook's
[`absStates`](Adding-a-rulebook.md#block-signalling-states)). There are
as many blocks as fit.

A line with signals for both directions is split at the same places for both: at each boundary the two signals, or distants,
stand back to back. There are as many blocks as fit both directions.

- **One block:** a distant stands up to `maxDistantDistance` (600 m) before the signal. There is none if it would be closer than
  `minDistantDistance` (200 m) to that signal or to any signal behind it.
- **Two blocks:** a distant stands where they meet.
- **Three or more:** an intermediate signal stands where each two meet, and there is no distant.

A distant stands only on the open line, never inside a post or a station, and never past a switch from its signal, spur switches
included. It moves to the nearest allowed place within its distances, or is left out. Two blocks whose boundary does not allow a
distant get one as a single block does.

A rulebook without an `abs` group has no intermediate signals, and every stretch counts as one block.

An intermediate signal is a mast with a number plate: the station its trains come from, their direction, and the distance from
that station in hundreds of metres. `HB E 123` is 12.3 km from HB.

## Intermediate signals in operation

- An intermediate signal is at stop and proceed while its block is occupied. You may pass it at restricted speed after stopping.
- The two directions share the track. A train that last moved against a direction holds every signal behind it at stop.
- A signal in front of a stretch with intermediate signals protects only the first block, so trains can follow each other.
- Its next signal is then an intermediate one, which never shows diverging or restricting. It is built without what it could only
  show for such a next signal, for example yellow over yellow.

## Placement variables

The numbers are in `SignalPlacement.json` in `Mods/tvardero.USSignals` in the game's folder, the same for every rulebook. The mod
writes the file when it starts if it is not there, so an update keeps your numbers. Delete it to get the defaults back. `//`
comments are allowed.

Changes apply when a save is loaded. Lengths and distances are in metres, and every number must be above zero.
`minDistantDistance` cannot be above `maxDistantDistance`. A missing name has its default. With a broken file or an unknown name
all numbers are the defaults, and the mod's options and the log say why. In multiplayer the host's numbers apply.

| Name | Default | Meaning |
|---|---|---|
| `trainLength` | 300 | A block at least this long fits a train, which can stop before the next signal. |
| `locoLength` | 25 | A yard block at least this long fits a locomotive. |
| `minBlockLength` | 600 | The braking distance of a train. |
| `minJunctionClearance` | 1.5 | The least distance along the track between a signal and the switch it stands before. |
| `trainWidth` | 3.4 | The width of the room a train takes, loads included. |
| `passthroughLength` | 130 | A "--" track shorter than this is a piece of a ladder, not a passthrough track. Also the shortest named yard or passthrough segment signalled, and the track its signals need before them. |
| `mastOffset` | 0.2 | From the side of a train to the near edge of a mast. |
| `dwarfOffset` | 0.05 | The same for a dwarf. |
| `mastWidth` | 0.61 | The width of a mast with its head. |
| `dwarfWidth` | 0.23 | The width of a dwarf. |
| `maxDistantDistance` | 600 | How far before its signal a distant stands, if there is room. |
| `minDistantDistance` | 200 | The closest a distant may be to its signal, and to any signal behind it. |

Names that earlier versions had, such as `signalOffset` or `trackClearance`, are accepted and do nothing.
