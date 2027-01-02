# Reading signals

US Signals uses route signalling: a signal says which way your route goes and what to expect, not how fast to run.

A signal is for the trains that have it on their right. Point at it to see its picture, the name of its aspect and its id, such as
`HB E1 east` (station or post, track, direction its trains run).

## Indications

| Indication | What to do |
|---|---|
| Stop | Do not pass. |
| Clear | Proceed. The route is straight, and the next signal lets you continue. |
| Approach | Proceed, prepared to stop at the next signal (it is at stop, or the track ends). |
| Diverging clear | Proceed over a diverging leg of a switch. The next signal lets you continue. |
| Diverging approach | Proceed over a diverging leg, prepared to stop at the next signal. |
| Advance approach | Proceed, prepared to stop at the signal after next. |
| Approach diverging | Proceed on the straight route. The next signal is set for a diverging route. |
| Advance approach diverging | Proceed on the straight route. The next signal shows approach diverging. |
| Approach restricting | Proceed on the straight route. The next signal is at restricting. |
| Advance approach restricting | Proceed on the straight route. The next signal shows approach restricting. |
| Diverging approach restricting | Proceed over a diverging leg. The next signal is at restricting. |
| Diverging approach diverging | Proceed over a diverging leg. The next signal is set for a diverging route too. |
| Restricting | The track ahead is occupied, or a switch is set against you. Proceed slowly and be able to stop short of it. |

What each of them looks like depends on the style of the signal:

| Signal style (mod options) | Page |
|---|---|
| Multi-chamber, searchlight, semaphore | [Default rulebook](Rulebook-test.md) |
| Colour position light (B&O) | [B&O signals](Rulebook-BnO.md) |
| Position light (PRR), colour position light (PRR) | [PRR signals](Rulebook-PRR.md) |

A semaphore arm shows red when level, yellow when half raised, green when upright and lunar when dropped. A semaphore head
that can only show red is a red lamp without an arm.

<img src="images/render_semaphore_lamp.png" width="300" alt="Semaphore with two arms and one with a red lamp below">

Mast and dwarf styles are chosen separately. Both kinds are main signals and follow the same rules. Below, each style shows
approach diverging on two heads.

![Masts of each style](images/render_masts.png)

![Dwarfs of each style](images/render_dwarfs.png)

## Restricting

A switch set against the route shows restricting, with no reservation needed, as long as the block is clear.

A signal in front of an occupied block shows stop. To pass it, reserve its route with the comms radio (signal reserving mode of
DV Signals). It then shows restricting until the reservation runs out.
This is so even when a switch is also set against the route.

Only signals at stations, and those in front of them, can show restricting. The others stay at stop while their block is
occupied, reserved or not, or a switch is set against the route, and have no lens for restricting.

## Other reasons for stop

- The route is reserved by another signal.
- A switch is lined into a spur. Spurs are not signalled.
- A train stands on a track that crosses yours, between the signal and its switch.

## Signal heads differ

Each signal is built only for the routes it has. A signal with no diverging route usually has one head, and lenses that could
never light are left out (B&O signals get covers over them), and so is a head or marker lamp for a kind of route the signal does
not have. A head that would only ever show red is left off.

## Intermediate signals

Signals at switches are control points. Intermediate (ABS) signals stand on the open line between them, never at a switch.
An intermediate signal has a number plate below its head.

| Indication | Meaning |
|---|---|
| Clear | Go on. |
| Advance approach | The signal after next asks for a stop. Four state block signalling only. |
| Advance approach diverging | The next signal shows approach diverging. |
| Approach diverging | The signal at the end of the line has a diverging route. |
| Approach restricting | The signal at the end of the line is at restricting. |
| Advance approach restricting | The next signal shows approach restricting. |
| Approach | Be prepared to stop at the next signal. |
| Stop and proceed | The block is occupied. Stop, then go on at restricted speed. |

With four state block signalling a signal in front of such a line shows advance approach too.

## Distant signals

A distant signal has a D plate below its head. It stands on the open line before another signal and tells what that signal shows.
A distant never shows stop and you may always pass it.

<img src="images/render_distants.png" width="500" alt="Distant signals at approach">

| Indication | Expect at the next signal |
|---|---|
| Approach clear | A straight route, clear or approach. |
| Approach diverging | A diverging route. |
| Approach restricting | Restricting. |
| Approach | Stop. Be prepared to stop. |
