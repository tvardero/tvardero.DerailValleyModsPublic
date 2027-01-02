# Using the mod

US Signals adds American style signals, controlled by [DV Signals](https://github.com/WhistleWiz/dv-signals). It is an early
version: route signalling only, no speed signalling yet. To install it, see the
[README](https://github.com/tvardero/tvardero.DerailValleyModsPublic#readme).

The mod selects itself as the Custom Pack of DV Signals, unless another pack is selected there. It changes DV Signals only
while it is on and selected. The signals of a loaded world stay until the save is loaded again.

## Options

The mod's entry in the Unity Mod Manager window (Ctrl+F10) has a head style for mast signals, dwarfs, distants and intermediate signals (the last two are always masts): multi-chamber,
searchlight, colour position light (B&O), semaphore, position light (PRR) or colour position light (PRR). Press Save to apply.

The options also select the [rulebook](Adding-a-rulebook.md), add one from a file, read the files again and open the rulebooks folder.

"Align switches on reserve" (on by default) lines the switches of a route when you reserve it. Turn it off to set every switch
yourself: reserving a route then fails until its switches are set for it. It applies at once.

Where signals stand is set in a file of its own, not in the options: see
[placement variables](Signal-placement.md#placement-variables).

## Signs

Two signs are placed from the track layout. A yard limit sign stands on every line from the open line into a station with
yards, beside the entry signal, or before the first switch where there is none. Its other side, which faces the yard, reads END YARD. A track
end sign stands in the middle of the track
before every dead end, just in front of its buffer stop where there is one, except at the far ends of turntable stalls.

<img src="images/render_signs.png" width="500" alt="Yard limit and track end signs">

## Multiplayer

In a game with the [Multiplayer](https://www.nexusmods.com/derailvalley/mods/1070) mod, the host's rulebook,
[placement variables](Signal-placement.md#placement-variables), signal styles and switch alignment apply to everyone. Players' own saved settings are left as they are. Only "Lamps cast light" is each
player's own choice. A player who does not have the host's rulebook file sees `Default - route signalling` instead, with a note in the options.
Rulebooks with the same name should be the same on every machine.

## Reporting an issue

Open an issue on [GitHub](https://github.com/tvardero/tvardero.DerailValleyModsPublic/issues). Say what you saw and at which
signal: point at it to see its id. Attach these two files, both in `Mods/tvardero.USSignals` in the game's folder:

1. `SignalDump.json`, the signal placement. With the world loaded, open the mod's options (Ctrl+F10), tick "Debug" and press
   "Dump signal placement". This writes the file.
2. The file of the rulebook you have selected, from the `Rulebooks` folder (Open folder in the options shows it). For
   `Default - route signalling` that is `Default-RouteSignalling.json`. With B&O or PRR signals, attach the files in `Rulebooks/BnOStyleHeads` or
   `Rulebooks/PRRStyleHeads` too. In multiplayer, attach the host's rulebook.
