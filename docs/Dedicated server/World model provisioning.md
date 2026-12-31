Dedicated server does not ship with the map/track model. Admin generates a model file using the client part of the dedicated server mod,
and uploads it to the server on first connection.

Server does not accept connections until the model has been uploaded.

(tbd - who is authorized to perform this upload; server has no admin list yet at first boot, see "Identity and administration.md")

World-modifying mods (track/switch layout) are version-fixated and require a reupload of the world image on upgrade, see
"Session lifecycle.md".
