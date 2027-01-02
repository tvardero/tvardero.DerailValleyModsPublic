# PRR signals

PRR signals show lines of lamps: level, "/", upright or "\\". The mod has them in two forms. Position light lamps are all amber
on masts and white on dwarfs. Colour position light masts colour each line, and their dwarfs show stop in red, with all other lamps white. What the
indications mean is in [Reading signals](Reading-signals.md).

A lower head is off where it would be at stop: only the top head shows stop. Places that a signal never lights have a metal cover.

PRR signals do not take their lights from the rulebook selected in the options. Its `signalType` only picks one of their own two
sets. The charts show the set for `route` rulebooks, such as `Default - route signalling`.

## Position light

### Control points, at switches

| Next signal | Current is clear | Current is diverging |
|---|---|---|
| **Clear** | <img src="images/prr_position_mast_G_O.png" width="48" alt="Clear, mast"> <img src="images/prr_position_dwarf_G_O.png" width="48" alt="Clear, dwarf"><br>Clear | <img src="images/prr_position_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/prr_position_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach diverging** | Uses "Clear" | <img src="images/prr_position_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/prr_position_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach restricting** | Uses "Clear" | Uses "Diverging clear" |
| **Approach** | <img src="images/prr_position_mast_G_O.png" width="48" alt="Clear, mast"> <img src="images/prr_position_dwarf_G_O.png" width="48" alt="Clear, dwarf"><br>Clear | <img src="images/prr_position_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/prr_position_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Diverging** | <img src="images/prr_position_mast_Y_G.png" width="48" alt="Approach diverging, mast"> <img src="images/prr_position_dwarf_Y_G.png" width="48" alt="Approach diverging, dwarf"><br>Approach diverging | Uses "Diverging approach" |
| **Restricting** | <img src="images/prr_position_mast_Y_O.png" width="48" alt="Approach, mast"> <img src="images/prr_position_dwarf_Y_O.png" width="48" alt="Approach, dwarf"><br>Approach | <img src="images/prr_position_mast_R_FY.png" width="48" alt="Diverging approach, mast"> <img src="images/prr_position_dwarf_R_FY.png" width="48" alt="Diverging approach, dwarf"><br>Diverging approach |
| **Stop** | <img src="images/prr_position_mast_Y_O.png" width="48" alt="Approach, mast"> <img src="images/prr_position_dwarf_Y_O.png" width="48" alt="Approach, dwarf"><br>Approach | <img src="images/prr_position_mast_R_FY.png" width="48" alt="Diverging approach, mast"> <img src="images/prr_position_dwarf_R_FY.png" width="48" alt="Diverging approach, dwarf"><br>Diverging approach |

<table>
<tr>
<td align="center"><img src="images/prr_position_mast_R_L.png" width="48" alt="Restricting, mast"> <img src="images/prr_position_dwarf_R_L.png" width="48" alt="Restricting, dwarf"><br>Restricting</td>
</tr>
</table>

### ABS signals, not at switches

<table>
<tr>
<td align="center"><img src="images/prr_position_mast_G_ODOT.png" width="48" alt="Clear"><br>Clear</td>
<td align="center"><img src="images/prr_position_mast_FG_ODOT.png" width="48" alt="Advance approach"><br>Advance approach</td>
<td align="center"><img src="images/prr_position_mast_Y_G.png" width="48" alt="Approach diverging"><br>Approach diverging</td>
<td align="center"><img src="images/prr_position_mast_Y_ODOT.png" width="48" alt="Approach"><br>Approach</td>
<td align="center"><img src="images/prr_position_mast_R_DOT.png" width="48" alt="Stop and proceed"><br>Stop and proceed</td>
</tr>
</table>

### Distant signals

| Next signal | Distant shows |
|---|---|
| **Clear** | <img src="images/prr_position_mast_G_O_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Approach diverging** | <img src="images/prr_position_mast_G_O_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Approach restricting** | Uses "Approach clear" |
| **Approach** | <img src="images/prr_position_mast_G_O_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Diverging** | <img src="images/prr_position_mast_Y_G_D.png" width="48" alt="Approach diverging"><br>Approach diverging |
| **Restricting** | <img src="images/prr_position_mast_Y_O_D.png" width="48" alt="Approach"><br>Approach |
| **Stop** | <img src="images/prr_position_mast_Y_O_D.png" width="48" alt="Approach"><br>Approach |

## Colour position light

### Control points, at switches

| Next signal | Current is clear | Current is diverging |
|---|---|---|
| **Clear** | <img src="images/prr_colour_mast_G_O.png" width="48" alt="Clear, mast"> <img src="images/prr_colour_dwarf_G_O.png" width="48" alt="Clear, dwarf"><br>Clear | <img src="images/prr_colour_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/prr_colour_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach diverging** | Uses "Clear" | <img src="images/prr_colour_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/prr_colour_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Approach restricting** | Uses "Clear" | Uses "Diverging clear" |
| **Approach** | <img src="images/prr_colour_mast_G_O.png" width="48" alt="Clear, mast"> <img src="images/prr_colour_dwarf_G_O.png" width="48" alt="Clear, dwarf"><br>Clear | <img src="images/prr_colour_mast_R_G.png" width="48" alt="Diverging clear, mast"> <img src="images/prr_colour_dwarf_R_G.png" width="48" alt="Diverging clear, dwarf"><br>Diverging clear |
| **Diverging** | <img src="images/prr_colour_mast_Y_G.png" width="48" alt="Approach diverging, mast"> <img src="images/prr_colour_dwarf_Y_G.png" width="48" alt="Approach diverging, dwarf"><br>Approach diverging | Uses "Diverging approach" |
| **Restricting** | <img src="images/prr_colour_mast_Y_O.png" width="48" alt="Approach, mast"> <img src="images/prr_colour_dwarf_Y_O.png" width="48" alt="Approach, dwarf"><br>Approach | <img src="images/prr_colour_mast_R_FY.png" width="48" alt="Diverging approach, mast"> <img src="images/prr_colour_dwarf_R_FY.png" width="48" alt="Diverging approach, dwarf"><br>Diverging approach |
| **Stop** | <img src="images/prr_colour_mast_Y_O.png" width="48" alt="Approach, mast"> <img src="images/prr_colour_dwarf_Y_O.png" width="48" alt="Approach, dwarf"><br>Approach | <img src="images/prr_colour_mast_R_FY.png" width="48" alt="Diverging approach, mast"> <img src="images/prr_colour_dwarf_R_FY.png" width="48" alt="Diverging approach, dwarf"><br>Diverging approach |

<table>
<tr>
<td align="center"><img src="images/prr_colour_mast_R_L.png" width="48" alt="Restricting, mast"> <img src="images/prr_colour_dwarf_R_L.png" width="48" alt="Restricting, dwarf"><br>Restricting</td>
</tr>
</table>

### ABS signals, not at switches

<table>
<tr>
<td align="center"><img src="images/prr_colour_mast_G_ODOT.png" width="48" alt="Clear"><br>Clear</td>
<td align="center"><img src="images/prr_colour_mast_FG_ODOT.png" width="48" alt="Advance approach"><br>Advance approach</td>
<td align="center"><img src="images/prr_colour_mast_Y_G.png" width="48" alt="Approach diverging"><br>Approach diverging</td>
<td align="center"><img src="images/prr_colour_mast_Y_ODOT.png" width="48" alt="Approach"><br>Approach</td>
<td align="center"><img src="images/prr_colour_mast_R_DOT.png" width="48" alt="Stop and proceed"><br>Stop and proceed</td>
</tr>
</table>

### Distant signals

| Next signal | Distant shows |
|---|---|
| **Clear** | <img src="images/prr_colour_mast_G_O_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Approach diverging** | <img src="images/prr_colour_mast_G_O_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Approach restricting** | Uses "Approach clear" |
| **Approach** | <img src="images/prr_colour_mast_G_O_D.png" width="48" alt="Approach clear"><br>Approach clear |
| **Diverging** | <img src="images/prr_colour_mast_Y_G_D.png" width="48" alt="Approach diverging"><br>Approach diverging |
| **Restricting** | <img src="images/prr_colour_mast_Y_O_D.png" width="48" alt="Approach"><br>Approach |
| **Stop** | <img src="images/prr_colour_mast_Y_O_D.png" width="48" alt="Approach"><br>Approach |
