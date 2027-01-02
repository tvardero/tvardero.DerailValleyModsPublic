# Signals by the `Default - route signalling` rulebook

`Default - route signalling` is the rulebook the mod ships with, in the file `Default-RouteSignalling.json`. It decides the aspects of multi-chamber, searchlight and semaphore signals. What the
indications mean is in [Reading signals](Reading-signals.md).

## Aspect chart

Find the next signal's aspect on the left and read across.

- **Clear** also stands for every advance approach aspect.
- **Diverging** stands for every diverging aspect.
- **Stop** also stands for stop and proceed, and for the end of the track.

### Signals at switches

The columns are this signal's own route.

| Next signal \ this signal | Clear | Diverging |
|---|---|---|
| **Clear** | <img src="images/lights_mast_G_R.png" width="32" alt="lights_mast_G_R"> Clear, G R | <img src="images/lights_mast_R_G.png" width="32" alt="lights_mast_R_G"> Diverging clear, R G |
| **Approach diverging** | <img src="images/lights_mast_FY_G.png" width="32" alt="lights_mast_FY_G"> Advance approach diverging, flashing Y, G | <img src="images/lights_mast_R_G.png" width="32" alt="lights_mast_R_G"> Diverging clear, R G |
| **Approach restricting** | <img src="images/lights_mast_FY_R.png" width="32" alt="lights_mast_FY_R"> Advance approach restricting, flashing Y, R | <img src="images/lights_mast_R_G.png" width="32" alt="lights_mast_R_G"> Diverging clear, R G |
| **Approach** | <img src="images/lights_mast_G_R.png" width="32" alt="lights_mast_G_R"> Clear, G R | <img src="images/lights_mast_R_G.png" width="32" alt="lights_mast_R_G"> Diverging clear, R G |
| **Diverging** | <img src="images/lights_mast_Y_G.png" width="32" alt="lights_mast_Y_G"> Approach diverging, Y G | <img src="images/lights_mast_Y_Y.png" width="32" alt="lights_mast_Y_Y"> Diverging approach diverging, Y Y |
| **Restricting** | <img src="images/lights_mast_Y_R.png" width="32" alt="lights_mast_Y_R"> Approach restricting, Y R | <img src="images/lights_mast_R_Y.png" width="32" alt="lights_mast_R_Y"> Diverging approach restricting, R Y |
| **Stop** | <img src="images/lights_mast_Y_R.png" width="32" alt="lights_mast_Y_R"> Approach, Y R | <img src="images/lights_mast_R_Y.png" width="32" alt="lights_mast_R_Y"> Diverging approach, R Y |

If the next signal is an intermediate signal, approach or approach restricting on it gives advance approach (flashing Y, R) on a
clear route.

Whatever the next signal shows, this one is at stop while the track ahead is occupied or its route is not available, and shows
restricting (R L) once you reserve it past an occupied block, if it is a signal that can.

### Intermediate signals

An intermediate signal has no switches, so the columns are the kind of signal that comes next.

| Next signal \ which is | Intermediate signal | Signal at a switch |
|---|---|---|
| **Clear** | <img src="images/lights_mast_G.png" width="32" alt="lights_mast_G"> Clear, G | <img src="images/lights_mast_G.png" width="32" alt="lights_mast_G"> Clear, G |
| **Approach diverging** | <img src="images/lights_mast_FY.png" width="32" alt="lights_mast_FY"> Advance approach diverging, flashing Y | <img src="images/lights_mast_FY.png" width="32" alt="lights_mast_FY"> Advance approach diverging, flashing Y |
| **Approach restricting** | <img src="images/lights_mast_FY.png" width="32" alt="lights_mast_FY"> Advance approach restricting, flashing Y | <img src="images/lights_mast_FY.png" width="32" alt="lights_mast_FY"> Advance approach restricting, flashing Y |
| **Approach** | <img src="images/lights_mast_FY.png" width="32" alt="lights_mast_FY"> Advance approach, flashing Y | <img src="images/lights_mast_FY.png" width="32" alt="lights_mast_FY"> Advance approach, flashing Y |
| **Diverging** |  | <img src="images/lights_mast_Y_G.png" width="32" alt="lights_mast_Y_G"> Approach diverging, Y G |
| **Restricting** |  | <img src="images/lights_mast_Y.png" width="32" alt="lights_mast_Y"> Approach restricting, Y |
| **Stop** | <img src="images/lights_mast_Y.png" width="32" alt="lights_mast_Y"> Approach, Y | <img src="images/lights_mast_Y.png" width="32" alt="lights_mast_Y"> Approach, Y |

An intermediate signal is at stop and proceed (R) while its block is occupied. An empty cell is a combination that does not
occur. A signal that can show approach diverging has two heads: its lower head is red in the other aspects.

### Distant signals

| Next signal | Distant shows |
|---|---|
| **Clear** | <img src="images/lights_mast_G_D.png" width="32" alt="lights_mast_G_D"> Approach clear, G |
| **Approach diverging** | <img src="images/lights_mast_G_D.png" width="32" alt="lights_mast_G_D"> Approach clear, G |
| **Approach restricting** | <img src="images/lights_mast_G_D.png" width="32" alt="lights_mast_G_D"> Approach clear, G |
| **Approach** | <img src="images/lights_mast_G_D.png" width="32" alt="lights_mast_G_D"> Approach clear, G |
| **Diverging** | <img src="images/lights_mast_FY_D.png" width="32" alt="lights_mast_FY_D"> Approach diverging, flashing Y |
| **Restricting** | <img src="images/lights_mast_Y_D.png" width="32" alt="lights_mast_Y_D"> Approach restricting, Y |
| **Stop** | <img src="images/lights_mast_Y_D.png" width="32" alt="lights_mast_Y_D"> Approach, Y |

## Aspects and their lights

On two heads the top one stands for the straight route and the bottom one for the diverging route. Lights are listed from the
top: R red, Y yellow, G green, L lunar (white), F flashing. Where two pictures are shown, they are the two head and the one head
signal.

A semaphore arm shows red when level, yellow when half raised, green when upright and lunar when dropped.

| Indication | Lights | Mast | Dwarf | Semaphore mast | Semaphore dwarf |
|---|---|---|---|---|---|
| Clear | G R | <img src="images/lights_mast_G_R.png" width="48" alt="lights_mast_G_R"> <img src="images/lights_mast_G.png" width="48" alt="lights_mast_G"> | <img src="images/lights_dwarf_G_R.png" width="48" alt="lights_dwarf_G_R"> <img src="images/lights_dwarf_G.png" width="48" alt="lights_dwarf_G"> | <img src="images/semaphore_mast_G_R.png" width="48" alt="semaphore_mast_G_R"> <img src="images/semaphore_mast_G.png" width="48" alt="semaphore_mast_G"> | <img src="images/semaphore_dwarf_G_R.png" width="48" alt="semaphore_dwarf_G_R"> <img src="images/semaphore_dwarf_G.png" width="48" alt="semaphore_dwarf_G"> |
| Advance approach diverging | flashing Y, G | <img src="images/lights_mast_FY_G.png" width="48" alt="lights_mast_FY_G"> | <img src="images/lights_dwarf_FY_G.png" width="48" alt="lights_dwarf_FY_G"> | <img src="images/semaphore_mast_FY_G.png" width="48" alt="semaphore_mast_FY_G"> | <img src="images/semaphore_dwarf_FY_G.png" width="48" alt="semaphore_dwarf_FY_G"> |
| Advance approach restricting | as advance approach |  |  |  |  |
| Advance approach | flashing Y, R | <img src="images/lights_mast_FY_R.png" width="48" alt="lights_mast_FY_R"> <img src="images/lights_mast_FY.png" width="48" alt="lights_mast_FY"> | <img src="images/lights_dwarf_FY_R.png" width="48" alt="lights_dwarf_FY_R"> <img src="images/lights_dwarf_FY.png" width="48" alt="lights_dwarf_FY"> | <img src="images/semaphore_mast_FY_R.png" width="48" alt="semaphore_mast_FY_R"> <img src="images/semaphore_mast_FY.png" width="48" alt="semaphore_mast_FY"> | <img src="images/semaphore_dwarf_FY_R.png" width="48" alt="semaphore_dwarf_FY_R"> <img src="images/semaphore_dwarf_FY.png" width="48" alt="semaphore_dwarf_FY"> |
| Approach diverging | Y G | <img src="images/lights_mast_Y_G.png" width="48" alt="lights_mast_Y_G"> | <img src="images/lights_dwarf_Y_G.png" width="48" alt="lights_dwarf_Y_G"> | <img src="images/semaphore_mast_Y_G.png" width="48" alt="semaphore_mast_Y_G"> | <img src="images/semaphore_dwarf_Y_G.png" width="48" alt="semaphore_dwarf_Y_G"> |
| Approach restricting | as approach |  |  |  |  |
| Approach | Y R | <img src="images/lights_mast_Y_R.png" width="48" alt="lights_mast_Y_R"> <img src="images/lights_mast_Y.png" width="48" alt="lights_mast_Y"> | <img src="images/lights_dwarf_Y_R.png" width="48" alt="lights_dwarf_Y_R"> <img src="images/lights_dwarf_Y.png" width="48" alt="lights_dwarf_Y"> | <img src="images/semaphore_mast_Y_R.png" width="48" alt="semaphore_mast_Y_R"> <img src="images/semaphore_mast_Y.png" width="48" alt="semaphore_mast_Y"> | <img src="images/semaphore_dwarf_Y_R.png" width="48" alt="semaphore_dwarf_Y_R"> <img src="images/semaphore_dwarf_Y.png" width="48" alt="semaphore_dwarf_Y"> |
| Diverging clear | R G | <img src="images/lights_mast_R_G.png" width="48" alt="lights_mast_R_G"> | <img src="images/lights_dwarf_R_G.png" width="48" alt="lights_dwarf_R_G"> | <img src="images/semaphore_mast_R_G.png" width="48" alt="semaphore_mast_R_G"> | <img src="images/semaphore_dwarf_R_G.png" width="48" alt="semaphore_dwarf_R_G"> |
| Diverging approach diverging | Y Y | <img src="images/lights_mast_Y_Y.png" width="48" alt="lights_mast_Y_Y"> | <img src="images/lights_dwarf_Y_Y.png" width="48" alt="lights_dwarf_Y_Y"> | <img src="images/semaphore_mast_Y_Y.png" width="48" alt="semaphore_mast_Y_Y"> | <img src="images/semaphore_dwarf_Y_Y.png" width="48" alt="semaphore_dwarf_Y_Y"> |
| Diverging approach restricting | as diverging approach |  |  |  |  |
| Diverging approach | R Y | <img src="images/lights_mast_R_Y.png" width="48" alt="lights_mast_R_Y"> | <img src="images/lights_dwarf_R_Y.png" width="48" alt="lights_dwarf_R_Y"> | <img src="images/semaphore_mast_R_Y.png" width="48" alt="semaphore_mast_R_Y"> | <img src="images/semaphore_dwarf_R_Y.png" width="48" alt="semaphore_dwarf_R_Y"> |
| Restricting | R L | <img src="images/lights_mast_R_L.png" width="48" alt="lights_mast_R_L"> <img src="images/lights_mast_L.png" width="48" alt="lights_mast_L"> | <img src="images/lights_dwarf_R_L.png" width="48" alt="lights_dwarf_R_L"> <img src="images/lights_dwarf_L.png" width="48" alt="lights_dwarf_L"> | <img src="images/semaphore_mast_R_L.png" width="48" alt="semaphore_mast_R_L"> <img src="images/semaphore_mast_L.png" width="48" alt="semaphore_mast_L"> | <img src="images/semaphore_dwarf_R_L.png" width="48" alt="semaphore_dwarf_R_L"> <img src="images/semaphore_dwarf_L.png" width="48" alt="semaphore_dwarf_L"> |
| Stop | R R | <img src="images/lights_mast_R_R.png" width="48" alt="lights_mast_R_R"> <img src="images/lights_mast_R.png" width="48" alt="lights_mast_R"> | <img src="images/lights_dwarf_R_R.png" width="48" alt="lights_dwarf_R_R"> <img src="images/lights_dwarf_R.png" width="48" alt="lights_dwarf_R"> | <img src="images/semaphore_mast_R_R.png" width="48" alt="semaphore_mast_R_R"> <img src="images/semaphore_mast_R.png" width="48" alt="semaphore_mast_R"> | <img src="images/semaphore_dwarf_R_R.png" width="48" alt="semaphore_dwarf_R_R"> <img src="images/semaphore_dwarf_R.png" width="48" alt="semaphore_dwarf_R"> |

The bottom head of a mast is left off where it could only show red, and so is the top head of a dwarf. A semaphore head that
stays but can only show red is a red lamp without an arm:

<img src="images/render_semaphore_lamp.png" width="300" alt="Semaphore with two arms and one with a red lamp below">

It has no one head lights for diverging routes, or for approach diverging, diverging approach diverging and
advance approach diverging, so such signals
get two heads. A signal with one head shows restricting on it. [B&O](Rulebook-BnO.md) tells of a diverging next signal with its
left marker lamps.

## Intermediate signals

Intermediate signals are always masts, with a number plate below the head that the pictures leave out. Where two pictures are
shown, they are the two head and the one head signal. The default rulebook uses four state block signalling.

| Indication | Lights, one head | Lights, two heads | Multi-chamber and searchlight | Semaphore |
|---|---|---|---|---|
| Clear | G | G R | <img src="images/lights_mast_G_R.png" width="48" alt="lights_mast_G_R"> <img src="images/lights_mast_G.png" width="48" alt="lights_mast_G"> | <img src="images/semaphore_mast_G_R.png" width="48" alt="semaphore_mast_G_R"> <img src="images/semaphore_mast_G.png" width="48" alt="semaphore_mast_G"> |
| Advance approach diverging | as advance approach | as advance approach |  |  |
| Advance approach restricting | as advance approach | as advance approach |  |  |
| Advance approach | flashing Y | flashing Y, R | <img src="images/lights_mast_FY_R.png" width="48" alt="lights_mast_FY_R"> <img src="images/lights_mast_FY.png" width="48" alt="lights_mast_FY"> | <img src="images/semaphore_mast_FY_R.png" width="48" alt="semaphore_mast_FY_R"> <img src="images/semaphore_mast_FY.png" width="48" alt="semaphore_mast_FY"> |
| Approach diverging |  | Y G | <img src="images/lights_mast_Y_G.png" width="48" alt="lights_mast_Y_G"> | <img src="images/semaphore_mast_Y_G.png" width="48" alt="semaphore_mast_Y_G"> |
| Approach restricting | as approach | as approach |  |  |
| Approach | Y | Y R | <img src="images/lights_mast_Y_R.png" width="48" alt="lights_mast_Y_R"> <img src="images/lights_mast_Y.png" width="48" alt="lights_mast_Y"> | <img src="images/semaphore_mast_Y_R.png" width="48" alt="semaphore_mast_Y_R"> <img src="images/semaphore_mast_Y.png" width="48" alt="semaphore_mast_Y"> |
| Stop and proceed | R | R R | <img src="images/lights_mast_R_R.png" width="48" alt="lights_mast_R_R"> <img src="images/lights_mast_R.png" width="48" alt="lights_mast_R"> | <img src="images/semaphore_mast_R_R.png" width="48" alt="semaphore_mast_R_R"> <img src="images/semaphore_mast_R.png" width="48" alt="semaphore_mast_R"> |

## Distant signals

A D plate below the head marks a distant.

| Indication | Light | Multi-chamber and searchlight | Semaphore |
|---|---|---|---|
| Approach clear | G | <img src="images/lights_mast_G_D.png" width="48" alt="lights_mast_G_D"> | <img src="images/semaphore_mast_G_D.png" width="48" alt="semaphore_mast_G_D"> |
| Approach diverging | flashing Y | <img src="images/lights_mast_FY_D.png" width="48" alt="lights_mast_FY_D"> | <img src="images/semaphore_mast_FY_D.png" width="48" alt="semaphore_mast_FY_D"> |
| Approach restricting | Y | <img src="images/lights_mast_Y_D.png" width="48" alt="lights_mast_Y_D"> | <img src="images/semaphore_mast_Y_D.png" width="48" alt="semaphore_mast_Y_D"> |
| Approach | Y | <img src="images/lights_mast_Y_D.png" width="48" alt="lights_mast_Y_D"> | <img src="images/semaphore_mast_Y_D.png" width="48" alt="semaphore_mast_Y_D"> |
