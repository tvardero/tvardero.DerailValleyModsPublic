## Topology

Dedicated server is a star topology: host <-> clients. There is no peer-to-peer connection between clients. "Host" in these docs refers to
the dedicated server process itself, not a player-hosted game instance.

## Switches

Client sends a request to change switch state. Switch state is stored on host.

## Turntables

Turntables are simulated by the player who uses them (client owns it), same as other PhysicsEntity-like objects. Host listens to state
updates and relays them to other nearby players.

## World clock

There will be a synchronized world clock. (tbd - sync mechanism, authority, drift correction)
