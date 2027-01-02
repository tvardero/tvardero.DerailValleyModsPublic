# Using the mod

US Signals adds American style signals, controlled by [DV Signals](https://github.com/WhistleWiz/dv-signals). It is an early
version: route signalling only, no speed signalling yet. To install it, see the
[README](https://github.com/tvardero/tvardero.DerailValleyModsPublic#readme).

The mod selects itself as the Custom Pack of DV Signals, unless another pack is selected there. It changes DV Signals only
while it is on and selected. The signals of a loaded world stay until the save is loaded again.

## Options

The mod's entry in the Unity Mod Manager window (Ctrl+F10) has a head style for mast signals, dwarfs, distants and intermediate signals (the last two are always masts): multi-chamber,
searchlight, colour position light (B&O), semaphore, position light (PRR) or colour position light (PRR). Press Save to apply.

The options also select the [rulebook](Adding-a-rulebook.md), add one from a file and open the rulebooks folder.

## Signs

Two signs are placed from the track layout. A yard limit sign stands on every line from the open line into a station with
yards, beside the entry signal, or before the first switch where there is none. A track end sign stands in the middle of the track
before every dead end, just in front of its buffer stop where there is one, except at the far ends of turntable stalls.

## Multiplayer

In a game with the [Multiplayer](https://www.nexusmods.com/derailvalley/mods/1070) mod, the host's rulebook, with its
`signalPlacementVariables`, and signal styles apply to everyone. Players' own saved settings are left as they are. Only "Lamps cast light" is each
player's own choice. A player who does not have the host's rulebook file sees `Default - route signalling` instead, with a note in the options.
Rulebooks with the same name should be the same on every machine.

## Debug

The "Debug" section of the options has "Dump signal placement". It writes every signal of the loaded world, and every place that
got none with the reason, and every track with its station, yard or post, to `SignalDump.json` in the mod's folder. Pointing at a
signal shows its name, the same one as in that file. The
[community map fork](https://github.com/tvardero/claude-places-signals-dv) draws the file on the map.
