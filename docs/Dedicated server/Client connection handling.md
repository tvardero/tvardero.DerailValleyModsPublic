Dedicated server does not simulate internal train system, and has no code / binaries to do so. Train movement completely relies on clients to send
correct position, speed and acceleration ("PSA") data. Clients do all simulations themselves, and it won't be validated by a server.

## Train simulation

Client that has interacted with any cars in a trainset will start simulating (awake) all cars in the whole trainset. This means that the client is now
responsible to simulate all physics for all cars, all internal systems, traction with rails on a slope, etc.

Trainset stops being simulated (goes to sleep) if all of the following hold:

- all locos are inactive (engine shutoff, electrics off, handbrake applied, brakeline cut off, coal not burning, injector and blowdown closed,
  pantograph down, temperatures below warning zones - basically nothing is being simulated on the train anymore);
- all cars and locos have zero speed and zero acceleration;
- at least one car or loco has handbrake applied;
- at least 1 minute passed from last player interaction.

## Client packet loss, error correction

If client starts to send packets unreliably (packet loss), train next position could still be determined by using previous PSA data, both on the host side
and on other clients' sides.

Once packets start arriving normally, error can be compensated slowly.

- For really small errors in position (few centimeters), correction is applied directly to data on the host side and other clients' sides.
- For larger errors in position, correction is applied as addition/reduction to speed.
- For really small errors in speed (few km/h), correction is applied directly to data on the host side and other clients' sides.
- For larger errors in speed, correction is applied as addition/reduction to acceleration.
- Errors in acceleration are always corrected directly to data on the host side and other clients' sides.

## Client desync / reconnection

If client does not respond in 5 seconds (configurable value), they are considered desynced and are forced to resync with host. Before that, train is
moving on previously known data. After that and until original client is resynced:

- if host settings specify to "freeze" the train during resync / connection loss - train is frozen;
- if host settings do not allow train to "freeze", train simulation will be passed to a different client;
- different client will be selected based on ping and performance score (based on graphics presets, free memory, free cpu);
- after simulation is passed to a different client, based on host settings, one of the options might be selected:
    - train will continue rolling to its demise, unless it has safety gadgets, which might stop it;
    - or train will apply emergency brake immediately after being passed to a different client;
- in the end, if train has completely stopped (frozen, stopped by gadgets, stopped by emergency brake, or naturally reaching speed 0 and not accelerating backward):
    - train will wait for 1 minute (configurable value) running idle, with or without applied brakes (depending on conditions above)
    - all train heads will shut down (diesel fuel cutoff, coal drop, disconnected from wiregrid) and apply handbrakes;
    - closest 3 cars to front-facing head will apply handbrake as well;
    - train will be dropped from simulation on the host and all clients' sides (PSA data all zeros), and will become idle.
    - job booklets (only for related cars in the trainset) will be moved from player's inventory to the first loco.

## Client has disconnected / was kicked with a moving trainset

If client has disconnected (gracefully / disconnection notification received by host), algorithm will be nearly the same as with desync/reconnection -
trainset is either frozen, or passed to a different client to simulate.

If client was kicked, trainset will be frozen immediately, engine shut down, handbrake applied, job booklets placed inside first loco.

## Volunteer simulation transfer

Dedicated server may allow transferring simulation of a trainset from one player to another, however both players need to acknowledge that:

- large distance between simulated train and the client who simulates creates large workload (twice the work, twice the amount of synchronized data)
- ping will be doubled, as all packets will be routed through dedicated server, not P2P.

## Packet forgery by client, cheating players

Clients might attempt to cheat and send PSA data that either can or cannot be realistic. For example:

- client might send data with unrealistic speed / acceleration, to move "fast" and finish jobs quicker to make easy money;
- client might send data with realistic speed / acceleration, however not matching the train's current conditions (steep incline, overloaded with cargo), to
  reduce or remove negative effects of stalling, to cover player mistakes, or to run too many jobs at the same time to make easy money;

In both cases, the most dedicated server can do is:

- validate incoming packets for rapid changes in position/speed/acceleration;
- validate speed and acceleration values to be within realistic bounds, given what engines are in trainset;
- validate stalling, given what engines are in trainset, where each car is on a slope, what grade is the slope, what weight each car has.

Players detected to send incorrect data could be:

- forced to resync (see "client desync / reconnection" above);
- kicked from server;

However because server does not have game code / binaries, this validation has to be reimplemented and might behave differently and produce different
values from the game.

Validation is not a first priority of dedicated server development right now, and server moderation should be present to kick those players while server
does not do that automatically. Do not assume server validation is enough for player moderation.
