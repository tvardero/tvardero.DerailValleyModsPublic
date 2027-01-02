# Signals by the `Default - route signalling` rulebook

`Default - route signalling` is the rulebook the mod ships with, in the file `Default-RouteSignalling.json`. It decides the aspects of multi-chamber, searchlight and semaphore signals. What the
indications mean is in [Reading signals](Reading-signals.md).

## Aspect chart

### Control points, at switches

| Next signal | Current is clear | Current is diverging |
|---|---|---|
| **Clear** | <img src="images/lights_mast_G_R.png" width="48" alt="Clear, mast"> <img src="images/lights_dwarf_G_R.png" width="48" alt="Clear, dwarf"><br>Clear | <img src="images/lights_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/lights_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach diverging** | <img src="images/lights_mast_FY_G.png" width="48" alt="Advance approach diverging, mast"> <img src="images/lights_dwarf_FY_G.png" width="48" alt="Advance approach diverging, dwarf"><br>Advance approach diverging | <img src="images/lights_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/lights_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach restricting** | <img src="images/lights_mast_FY_R.png" width="48" alt="Advance approach restricting, mast"> <img src="images/lights_dwarf_FY_R.png" width="48" alt="Advance approach restricting, dwarf"><br>Advance approach restricting | <img src="images/lights_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/lights_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach** | <img src="images/lights_mast_G_R.png" width="48" alt="Clear, mast"> <img src="images/lights_dwarf_G_R.png" width="48" alt="Clear, dwarf"><br>Clear | <img src="images/lights_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/lights_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Diverging** | <img src="images/lights_mast_Y_G.png" width="48" alt="Approach diverging, mast"> <img src="images/lights_dwarf_Y_G.png" width="48" alt="Approach diverging, dwarf"><br>Approach diverging | <img src="images/lights_mast_Y_Y.png" width="48" alt="Diverging approach diverging, mast"> <img src="images/lights_dwarf_Y_Y.png" width="48" alt="Diverging approach diverging, dwarf"><br>Diverging approach diverging |
| **Restricting** | <img src="images/lights_mast_Y_R.png" width="48" alt="Approach restricting, mast"> <img src="images/lights_dwarf_Y_R.png" width="48" alt="Approach restricting, dwarf"><br>Approach restricting | <img src="images/lights_mast_R_Y.png" width="48" alt="Diverging approach restricting, mast"> <img src="images/lights_dwarf_R_Y.png" width="48" alt="Diverging approach restricting, dwarf"><br>Diverging approach restricting |
| **Stop** | <img src="images/lights_mast_Y_R.png" width="48" alt="Approach, mast"> <img src="images/lights_dwarf_Y_R.png" width="48" alt="Approach, dwarf"><br>Approach | <img src="images/lights_mast_R_Y.png" width="48" alt="Diverging approach, mast"> <img src="images/lights_dwarf_R_Y.png" width="48" alt="Diverging approach, dwarf"><br>Diverging approach |

### ABS signals, not at switches

| Next signal | Current shows |
|---|---|
| **Clear** | <img src="images/lights_mast_G.png" width="48" alt="Clear"><br>Clear |
| **Approach diverging** | <img src="images/lights_mast_FY.png" width="48" alt="Advance approach diverging"><br>Advance approach diverging |
| **Approach restricting** | <img src="images/lights_mast_FY.png" width="48" alt="Advance approach restricting"><br>Advance approach restricting |
| **Approach** | <img src="images/lights_mast_FY.png" width="48" alt="Advance approach"><br>Advance approach |
| **Diverging** | <img src="images/lights_mast_Y_G.png" width="48" alt="Approach diverging"><br>Approach diverging |
| **Restricting** | <img src="images/lights_mast_Y.png" width="48" alt="Approach restricting"><br>Approach restricting |
| **Stop** | <img src="images/lights_mast_Y.png" width="48" alt="Approach"><br>Approach |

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
