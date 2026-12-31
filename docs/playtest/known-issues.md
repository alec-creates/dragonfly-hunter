# Known issues

What friends should expect from this build. Pin the list, or paste it into `#announcements`, so a missing feature is not reported as a surprise.

These match the current game. Anything not listed here is worth reporting.

## The host is the marsh

There is no host migration. When the host leaves or presses **Close marsh**, the marsh ends and everyone returns to single-player. The panel says "The host closed the marsh."

If your own connection drops and the host is still there, **Rejoin last marsh** is the way back. If the host already left, that session is gone.

## You can play a dragonfly or a praying mantis

Moths are prey, not a playable species. Older builds had it the other way round.

Only an Apex Elder can lay eggs. A dragonfly lays them at the better pond. A mantis must hold the territory in the middle of the marsh and lays them on the reed there. It can also keep hunting.

Wild mantises often wait beside perches and in the reeds. One that has charged an ambush can kill a dragonfly outright. Look before you land.

## The last build does not meet this one

Players on an older build cannot join this one, even if the version number looks the same.

## Wild dragonflies do not start dragonfly fights

Wild dragonflies hunt moths. They do not fly over and open a fight with a dragonfly.

If a dragonfly bites a wild dragonfly, that wild dragonfly holds a grudge for a few seconds and bites back. That chase is the whole rivalry. They will not pick it on their own.

## Fights start after you emerge

Other players can see your juvenile, but they cannot bite it or be bitten by it. You join the shared marsh as an adult, after you molt.

The adult bite is left click or F.

## A few smaller ones you will see

- **Birds hunt dragonflies, wild moths and mantises in the open.** A mantis that keeps still or hides is safe.
- **The time of day changes once when you join** somebody else's marsh, because everyone there shares the host's clock. Hosting and leaving no longer change it.
- **You cannot see another player focus.** Their strikes, catches and perching do show.
- **A catch you see from another player can be a guess.** If a plant, a bird or a mantis takes a bug right beside a dragonfly, it can look as if the dragonfly grabbed it. Food is always counted correctly.
- **Pouncing backward.** A mantis holding S while it pounces goes backward.
- **The version is not on screen.** It is `label` and `playerVersion` in `dragonfly-hunter_Data\StreamingAssets\build-info.json`. Two different numbers never meet. A development build (`-dev`) never meets a release build.
- **Talk is V.** Hold V, or the gamepad View / Share button. Open mic and mute live on the marsh panel. There is no settings screen for volume or a different key.
- **The world is still a greybox.** Bugs are simple stand-ins. Expect placeholder shapes.
- **Saves are local.** `lineage.json` under `%USERPROFILE%\AppData\LocalLow\DefaultCompany\dragonfly-hunter`. Nothing is in the cloud. Your bloodline is in `bloodline.json` beside it. Deleting them starts you over.
