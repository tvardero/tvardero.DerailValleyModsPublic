- simulated clients - yes, a CLI client connects to the server and simulates a player session (connect/auth, chat, etc.) for manual/scripted
  testing without launching the actual game, including streaming fake/fabricated entity data packets (e.g. PSA data, see "Client connection
  handling.md") to exercise server-side handling without a real game client;
- unit tests - yes;
- integration tests - yes.
