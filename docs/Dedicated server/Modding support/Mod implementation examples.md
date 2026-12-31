## Weather system

All weather events are generated well-ahead, probably for a few days ahead. Information is sent to clients on initial sync, and never again
synchronized, unless a new weather schedule is generated. When client receives a new weather schedule, old one is overridden. Client is responsible for
replaying weather.

Vfx and sfx for weather events (like lightning strikes) are generated beforehand as well, together with weather schedule.

This could be done as a mod: on server side for generation, and on client side for replay. This could be a native dedicated server functionality as
well.

## Custom jobs generation, custom cargo, custom cars

All jobs are generated on server side given what cars and cargo are available at station, and what buy orders from other stations exist.

In vanilla, jobs and cars are generated randomly when player approaches a station. Cars are placed randomly on all tracks, except those that already
have incoming job from other station active. Jobs are generated for those cars - load empty cars and place them on output tracks, unload cars from
input tracks and put empty cars on storage, move cars from storage to other station, haul cars from output of one station to input of other station.

Dedicated server could reproduce this behavior, but will not always be able to "despawn" and "respawn" cars and jobs, because there might be
situations where a station never gets to unload because of high volume of players. Dedicated server otherwise will behave like "Persistent Jobs" mod from
the go, remembering what empty and full cars exist at station, and on what tracks. As well as remembering assigned jobs for them. Car and job
generation may be overridden by server-side mod, if someone wants to change that behavior.

Client, on approach to station, requests info from server about what cars and jobs exist on the station. Client may supply information about current
active jobs, so if no one else is on the station, server might clear input tracks for the player. Cars are spawned and placed on client game instance.

If mod wants to add custom cars and custom types of jobs, it should register itself on both sides: on server side for car and job generation, on client
side for resources, textures, animations, etc. Same applies both for cars and for jobs (job might require custom job booklet model on client side).

## Signals

Signals are computed on server side as soon as blocks info changes on server side. Signals might be computed either eagerly for all signals possible
(applicable for small maps, like vanilla game size maps), or could be computed on demand by client only for specified region/path (for bigger maps).

As client does not always know about nearby trains, and they are not always rendered or even present in memory, signal evaluation should be only done
on the side which always has that information - server.

Mod for signals (framework like DV Signals, and its custom packs) should register itself on both sides: on server for signal evaluation, and on
client for signal models and replay. In case of "DV Signals" mod custom packs (Polish signals, Russian signals, etc.), if pack has non-default aspect
evaluation logic, it should also register itself on server side.

## Custom items, custom gadgets

As server does not simulate anything, except moving trains, registering logic for gadgets is not required. Gadgets
are not active while player is not on the train, and train is not being simulated by that player. Gadget logic is working only on client side for
clients that run the locomotive, and then shared from that client with server and other clients if necessary. Behavioral gadgets have no need to share
that information (they can still share sfx and vfx with other clients though). Cosmetic gadgets don't have any behavior at all, only visuals.

Custom items if they have no logic - don't have to have a mod for server side. Registering on client side is enough, just share custom data via
`Dictionary<string, object> Metadata` property and do whatever you want on client side with that data.

If custom items are "alive", have some logic, and they could not be associated with a train or a client to be simulated on - then they have to have a
server side mod that will run that logic. In this case logic should only be evaluated on server side and be synchronized with clients for "replay".
Examples could be some custom signals, interactive time-based signs, RNG-based items (where result of random picking should be the same across all
clients).

If custom item/gadget is interactive and requires a trusted environment (does not trust client side evaluation) - then it can register itself on
server side as a mod. However if this item requires some data that is only available on client side - like brake pipe pressure, throttle, traction
motor temperature - that item mod is responsible for delivering this information from client to server. Server does not validate this information, and
this information from client might not be trustworthy.
