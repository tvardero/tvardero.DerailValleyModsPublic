For track simulation i care about following properties:

- "track" as set of curves;
- whether part of track ("segment") is occupied currently, or is reserved, and if reserved - to what "reservation"
- switches, and to what track they are aligned;
- turntables, and to what tracks are they connected right now, and their current rotation;
- to reduce memory usage, only necessary tracks are loaded from graph database into server memory;
- tracks that are not loaded in memory may still be occupied by "idle" trains


## Simulation:

State:

- current active trainsets
- track cache
- active reservations
- 

Update tick (every 0.5 seconds):

1. Move active trainsets
2. Occupy and free segments