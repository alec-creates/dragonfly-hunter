# Known issues

What friends should expect from this build. Pin the list, or paste it into `#announcements`, so a missing feature is not reported as a surprise.

These match the current game. Bite rules, flee, and the life recap are in the marsh. The gaps below are the ones that are still only rules, or still missing.

## The host is the marsh

There is no host migration. When the host leaves or presses **Close marsh**, the marsh ends and everyone returns to single-player. The panel says "The host closed the marsh."

If your own connection drops and the host is still there, **Rejoin last marsh** is the way back. If the host already left, that session is gone.

## You can play a dragonfly or a moth

The praying mantis is not playable. On species select it is locked for 60 Eco-Points, and after you unlock it the card still says **Coming soon**.

Mantis NPCs in the reed thicket are in the game. One that has charged an ambush can bite you from the reeds, and that bite can kill. Stay high over that thicket.

## Wild dragonflies do not start dragonfly fights

Wild dragonflies hunt moths. They do not fly over and open a fight with a dragonfly.

If a dragonfly bites a wild dragonfly, that wild dragonfly holds a grudge for a few seconds and bites back. That chase is the whole rivalry. They will not pick it on their own.

## Helping on a kill pays nothing

Eco-Points for a kill go to the bug that lands the killing bite, at the moment it lands. Damage you dealt on a bug someone else finished does not earn Eco-Points.

## Fights start after you emerge

Your nymph pond and your caterpillar meadow are on your machine. Other players cannot see them, bite them, or be bitten by them. You show up in the shared marsh as an adult, after you molt or pupate.

The jaw (nymph) and the scurry (caterpillar) are for that private stage. The adult bite is left click or F, and only a dragonfly has one. A moth's adult fight is fleeing and dodging.

## A few smaller ones you will see

- **Birds chase dragonflies.** They leave moths alone.
- **Player moths are bitten, not scooped.** Wild moths and flies still go into a dragonfly's leg basket. Another player's moth does not. Their colliders are off on your machine so the basket cannot take them.
- **The egg screen says "better pond"** after a moth lays on the host plant. The lay still counts, and the life recap still shows.
- **Menus are the mouse.** Perk cards also take 1, 2, and 3. A gamepad does not drive those cards. Esc frees the mouse so you can reach the marsh panel. The click that captures the mouse is not a bite.
- **The version is not on screen.** It is `label` and `playerVersion` in `dragonfly-hunter_Data\StreamingAssets\build-info.json`. Two different numbers never meet. A development build (`-dev`) never meets a release build.
- **Talk is V.** Hold V, or the gamepad View / Share button. Open mic and mute live on the marsh panel. There is no settings screen for volume or a different key.
- **The world is still a greybox.** NPC moths and mantises are simple stand-ins. Expect placeholder shapes.
- **Saves are local.** `lineage.json` under `%USERPROFILE%\AppData\LocalLow\DefaultCompany\dragonfly-hunter`. Nothing is in the cloud. Deleting that file wipes the lineage, discovered genes, and Eco-Points.
