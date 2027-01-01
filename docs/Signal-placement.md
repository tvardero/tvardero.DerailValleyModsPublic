# Where signals stand

Signals are placed by US practice, worked out from the track when a world loads. The distances and lengths below are the
defaults: a rulebook can change them with its [placement variables](Adding-a-rulebook.md#placement-variables).

- Switches closer together than a train length (the rulebook's `trainLength`, 200 m by default) form one interlocking, with signals only on the tracks that enter it.
- Every track is sorted into stations (yards, service tracks and the tracks around them), posts (groups of switches on the open
  line too close for a block between them), spurs, abandoned track and open line. The mainline is the open line and, inside a
  station, the fastest ways from its passenger platforms and passthrough tracks (named "--", with a way out from both ends) to
  every line that leaves it. A station with neither has the fastest way from each line that enters it to each neighbouring
  station beyond it. A yard track on the mainline counts as a passthrough track and has masts where its yard has signals.
- Each station's tracks are sorted into the mainline, yards the mainline runs through, and the rest. The mainline runs through
  a yard that has a passenger platform, or has a passthrough track or a track on the mainline and does not head into a dead end
  (some track of it leads to the mainline from both ends). A yards need the platform. A passthrough track belongs to the yard
  whose ladder it joins.
- A yard the mainline runs through has signals on its tracks and ladder. Every other yard and every service area has none
  inside and none facing in: only one on each way out, at the last place before the mainline that all trains from a track pass.
- In a yard with signals, tracks that join into one lead share a signal on it. Where a ladder runs straight into the mainline,
  and in yards that trains depart from, each track has its own. A mainline through a station counts as the lead only where four
  or more tracks join into it and it is shorter than 300 m. Tracks that lead only to more sidings have none.
- A station that hangs off a junction by a single line under 300 m, cut off from all other stations, has a signal out on
  that line and one into the station, and no others, unless the game gives it a passenger platform. A station at the end of a
  branch line is signalled like any other.
- Spurs and abandoned track have no signals, not even at their exits. Buffer ends have none.
- A signalled yard's through track of 100 m or more is signalled at both ends, and so is a road of 300 m or more through a
  station.
- A switch area behind a single lead, with up to 8 switches, is hand-thrown and only the lead is signalled.
- Signals stand on the right, clear of the neighbouring track. Where there is no room anywhere, a dwarf stands nearer its
  own track, in the middle of the gap to the next one.
- A signal stands before a rail crossing, never past it or between two close together, so that its block holds them. Crossings
  at different heights are bridges and do not count. Where there is no room between a crossing and the switch,
  the signal goes behind the switch. A signal with a crossing between it and its switch shows stop while a train is on the
  crossed track.
- The mainline and a yard's through tracks have masts, and so has the exit from a passenger platform (a track named
  "-LP"). With the Passenger Jobs mod, its platforms count too, rural stations included (read from the mod's station list, so
  updates and custom stations carry over). In multiplayer the host's list counts for everyone. Everything else has dwarfs. Where no
  mast fits, a dwarf is used.
- In a tunnel a mast signal has no mast: its heads hang at half their height from a bracket on the wall. Tunnels are found
  once the player is within 300 m. Dwarfs stay on the ground.
- There are no intermediate block signals yet.
