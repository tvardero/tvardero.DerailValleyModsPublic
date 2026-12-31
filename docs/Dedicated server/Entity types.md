Entities may be created or removed by host or by clients. Creation/removal is notified to everyone else, and recorded in world data on
host, see "Session lifecycle.md". (tbd - NetId allocation scheme)

## PlayerEntity

Describes a player character. Totally controlled by player, all logic is contained on client side only.

Synchronized with host and other clients:

- [always when moving] 3D position and rotation (relative if on mount or on moving platform, absolute otherwise);
- [always when non-zero] speed;
- [on change] held item (as PhysicsEntity, it synchronizes itself as well, see below);
- [on change] model (skin);
- [on change] non-automatic animation, sfx, vfx;
- [on change] serializable custom data/state.

## PhysicsEntity

Describes a physics object, not controlled by player. Are simulated by the last player who interacted with it.

Synchronized with host and other clients:

- [always when moving] 3D position and rotation (absolute if not attached to anything, relative to parent if held, attached, or on moving platform);
- [always when non-zero] speed and acceleration;
- [on change] non-automatic animation, sfx, vfx;
- [on change] serializable custom data/state.

## VehicleEntity

Extends from PhysicsEntity.

Describes a non-rail vehicle. Simulated by player who is controlling / driving it. If multiple players are capable of controlling - simulated by
player sitting in primary mount spot (interactions of other players are streamed across all players on the vehicle). If not applicable - by first
player who interacted with it until they exit the vehicle, then simulation is passed to next player in vehicle.

Synchronized with host and other clients:

- [always when moving] 3D position and rotation (relative if on moving platform, absolute otherwise);
- [always when non-zero] speed and acceleration;
- [on change] attached items (as PhysicsEntity, they synchronize themselves as well, see above);
- [on change] non-automatic animation, sfx, vfx;
- [on change] serializable custom data/state.

## RailcarEntity

Extends from PhysicsEntity.

Describes a non-propelling rail vehicle. Simulated by a player who interacted with it last. Interaction with one car will awake all cars in the same
trainset and assign them to that player.

Coupling, uncoupling, and derailment are simulated by the client currently driving the train (tbd - which client is authoritative when two
actively-driven trainsets couple together).

Derailed cars stop using rail position tracking and become freemove objects, same as a plain PhysicsEntity.

## RailcarVehicleEntity

Extends from RailcarEntity.

(tbd)

## PlayerProgress

Unlike the entities above, not a networked/simulation entity - a database entity (EF Core, general server data store, see "Deployment and
administration/Persistence.md"), keyed on account id (same account id model as RBAC, see "Deployment and administration/Identity and
administration.md"), independent of which auth method reached the account. (tbd - what "progress" covers: money, completed jobs, unlocked
licenses/garages, playtime, etc. - not yet decided)