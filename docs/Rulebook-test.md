# Signals by the `Default - route signalling` rulebook

`Default - route signalling` is the rulebook the mod ships with, in the file `Default-RouteSignalling.json`. It decides the aspects of multi-chamber, searchlight and semaphore signals. What the
indications mean is in [Reading signals](Reading-signals.md).

## Aspect chart

### Signals at switches

| Next signal \ this signal | Clear | Diverging |
|---|---|---|
| **Clear** | <img src="images/lights_mast_G_R.png" width="48" alt="Clear, mast"> <img src="images/lights_dwarf_G_R.png" width="48" alt="Clear, dwarf"><br>Clear | <img src="images/lights_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/lights_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach diverging** | <img src="images/lights_mast_FY_G.png" width="48" alt="Advance approach diverging, mast"> <img src="images/lights_dwarf_FY_G.png" width="48" alt="Advance approach diverging, dwarf"><br>Advance approach diverging | <img src="images/lights_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/lights_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach restricting** | <img src="images/lights_mast_FY_R.png" width="48" alt="Advance approach restricting, mast"> <img src="images/lights_dwarf_FY_R.png" width="48" alt="Advance approach restricting, dwarf"><br>Advance approach restricting | <img src="images/lights_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/lights_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach** | <img src="images/lights_mast_G_R.png" width="48" alt="Clear, mast"> <img src="images/lights_dwarf_G_R.png" width="48" alt="Clear, dwarf"><br>Clear | <img src="images/lights_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/lights_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Diverging** | <img src="images/lights_mast_Y_G.png" width="48" alt="Approach diverging, mast"> <img src="images/lights_dwarf_Y_G.png" width="48" alt="Approach diverging, dwarf"><br>Approach diverging | <img src="images/lights_mast_Y_Y.png" width="48" alt="Diverging approach diverging, mast"> <img src="images/lights_dwarf_Y_Y.png" width="48" alt="Diverging approach diverging, dwarf"><br>Diverging approach diverging |
| **Restricting** | <img src="images/lights_mast_Y_R.png" width="48" alt="Approach restricting, mast"> <img src="images/lights_dwarf_Y_R.png" width="48" alt="Approach restricting, dwarf"><br>Approach restricting | <img src="images/lights_mast_R_Y.png" width="48" alt="Diverging approach restricting, mast"> <img src="images/lights_dwarf_R_Y.png" width="48" alt="Diverging approach restricting, dwarf"><br>Diverging approach restricting |
| **Stop** | <img src="images/lights_mast_Y_R.png" width="48" alt="Approach, mast"> <img src="images/lights_dwarf_Y_R.png" width="48" alt="Approach, dwarf"><br>Approach | <img src="images/lights_mast_R_Y.png" width="48" alt="Diverging approach, mast"> <img src="images/lights_dwarf_R_Y.png" width="48" alt="Diverging approach, dwarf"><br>Diverging approach |

### Intermediate signals

| Next signal \ which is | Intermediate signal | Signal at a switch |
|---|---|---|
| **Clear** | <img src="images/lights_mast_G.png" width="48" alt="Clear"><br>Clear | <img src="images/lights_mast_G.png" width="48" alt="Clear"><br>Clear |
| **Approach diverging** | <img src="images/lights_mast_FY.png" width="48" alt="Advance approach diverging"><br>Advance approach diverging | <img src="images/lights_mast_FY.png" width="48" alt="Advance approach diverging"><br>Advance approach diverging |
| **Approach restricting** | <img src="images/lights_mast_FY.png" width="48" alt="Advance approach restricting"><br>Advance approach restricting | <img src="images/lights_mast_FY.png" width="48" alt="Advance approach restricting"><br>Advance approach restricting |
| **Approach** | <img src="images/lights_mast_FY.png" width="48" alt="Advance approach"><br>Advance approach | <img src="images/lights_mast_FY.png" width="48" alt="Advance approach"><br>Advance approach |
| **Diverging** |  | <img src="images/lights_mast_Y_G.png" width="48" alt="Approach diverging"><br>Approach diverging |
| **Restricting** |  | <img src="images/lights_mast_Y.png" width="48" alt="Approach restricting"><br>Approach restricting |
| **Stop** | <img src="images/lights_mast_Y.png" width="48" alt="Approach"><br>Approach | <img src="images/lights_mast_Y.png" width="48" alt="Approach"><br>Approach |

### Distant signals

| Next signal | Distant shows |
|---|---|
| **Clear** | <img src="images/lights_mast_G_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Approach diverging** | <img src="images/lights_mast_G_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Approach restricting** | <img src="images/lights_mast_G_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Approach** | <img src="images/lights_mast_G_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Diverging** | <img src="images/lights_mast_FY_D.png" width="48" alt="Approach diverging"><br>Approach diverging |
| **Restricting** | <img src="images/lights_mast_Y_D.png" width="48" alt="Approach restricting"><br>Approach restricting |
| **Stop** | <img src="images/lights_mast_Y_D.png" width="48" alt="Approach"><br>Approach |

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
