# Itch.io page copy

For a **Restricted** itch.io page. People with a download key can get the build. The page stays out of search and off your public profile. Setup, butler, and keys are in `RELEASING.md`. Leave the project Restricted. A Draft link cannot be downloaded, and a Public page is the wrong audience for this build.

Paste the sections below into the itch editor. The screenshot list at the end is for you, not for the page.

## Tagline

Live a bug's life in one greybox marsh, then share the sky with friends.

## Description

Dragonfly Hunter is an early Windows playtest of a life-cycle survival game. You pick a dragonfly or a moth and live one generation in a single marsh: grow up, emerge, eat, lay eggs, and spend what you learned on the next body. Dragonflies hunt. Moths sip nectar and try not to get eaten. The art is still grey boxes and simple shapes, and the game will change between builds.

Up to 12 people can share that marsh over the internet. You do not open a port. Your childhood (the pond, or the meadow) is yours alone. Once you emerge, everyone can see you. Wild moths, dragonflies, and mantises fill the gaps. Hold a key to talk, and voices fade as you fly apart. If the person hosting leaves, the marsh ends for everyone.

## Features

- One continuous marsh. Molting, dying, and hatching do not load a new level.
- Play a dragonfly: nymph in the pond, instar perk, molt in the reeds, emergence perk, then flight, flies, birds, and eggs at the better pond.
- Play a moth: caterpillar in the meadow grass, cocoon, then a slower flight among flowers. Four sips of nectar, then eggs on the host plant.
- A praying mantis is on the species card and is not playable yet. Mantis NPCs still wait in the reeds.
- Wild bugs stock the marsh and thin out as players join. Scoop wild moths and flies into your basket. Bite other adult bugs once you have emerged.
- Dragonflies bite with the mouse or F. Holding Shift flees. A fresh adult is protected for a few seconds.
- Eco-Points for a kill arrive when the bite lands. A life recap (time, growth, damage, eggs, what you ate) shows when you die and again after you lay eggs.
- Evolution between generations: body parts, one mutation, and rare genes you unlock by eating rare prey.
- Quick Play, a browser of public marshes, public or private host, and join-by-code. Everyone must be on the same version.
- Proximity voice. Hold V to talk, or turn on open mic. Full volume within 6 metres, silent by 40.

## Controls

Left Shift is the Shift key on the left. Click the game once to capture the mouse. Esc gives it back so you can use the marsh panel.

### Dragonfly nymph (your pond, private)

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Swim forward / back | W / S, or Up / Down | Left stick up / down |
| Turn | A / D, or Left / Right | Left stick left / right |
| Jet dash | Left Shift | B / Circle |
| Strike (jaw, for prey) | Space, or left click | A / Cross |
| Molt (grown, in a reed bed) | E | Y / Triangle |

The fish will not enter a nursery patch. A new nymph starts in the nursery furthest from the fish. Hide in reeds when it hunts the open water.

### Moth caterpillar (the meadow, private)

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Crawl forward / back | W / S, or Up / Down | Left stick up / down |
| Turn | A / D, or Left / Right | Left stick left / right |
| Scurry | Left Shift | B / Circle |
| Pupate (grown) | E | Y / Triangle |

Crawl over leaves to eat. There is no bite at this stage.

### In the air (dragonfly or moth)

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Look | Mouse | Right stick |
| Fly | W A S D | Left stick |
| Climb | Space (hold) | RB / R1 |
| Drop | Left Ctrl, or C (hold) | LB / L1 |
| Dart (dragonfly) or flutter (moth) | Left Shift (tap) | A / Cross, or RT / R2 |
| Flee | Left Shift (hold) | Hold A / Cross, or RT / R2 |
| Lay eggs | Hold E | Hold Y / Triangle |
| Bite (dragonfly only) | Left click while the mouse is captured, or F | X / Square |

A moth's Shift is a short flutter, and the moth sinks a little when you are not climbing. Birds chase dragonflies. They leave moths alone. A moth cannot bite. Dragonflies bite a bug that is close and roughly in front of them. The line under your vitality bar repeats the bite and flee keys.

Hover a moth inside a yellow flower to sip. The glowing purple flower is a milestone. With a full nectar bar, hold E on the dark green host plant in the meadow's north-west corner.

A dragonfly needs 3 flies (wild moths count) before the better pond will take eggs. Extra catches past that are a clutch bonus, and the birds get meaner.

### Cards, death, and voice

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Pick an instar or emergence perk | Click a card, or 1 / 2 / 3 | Mouse |
| Hatch, or start over after death | R | Start / Options |
| Keep your last species | R, on the species card | Start / Options |
| Talk | Hold V | Hold View / Share |
| Open mic, mute | Toggles on the marsh panel (top right) | Mouse |

Perk cards and the evolution screen are clicked. A gamepad flies and swims, and it does not drive those cards.

## System requirements

| | |
| --- | --- |
| OS | Windows 64-bit. This is the only build. Windows 10 or 11 is the intended target. Confirm it on the machines you care about before you promise a minimum. |
| CPU, GPU, RAM | Not measured yet. After the second-PC check in `playtest-checklist.md`, add what that PC was if you want numbers here. |
| Internet | Needed to meet other players. Traffic goes out through Unity Relay. Nobody forwards a port. |
| Microphone | Optional. Voice needs it, and Windows has to allow desktop apps to use the microphone. |
| Audio | Headphones when two PCs are in the same room. |
| Input | Keyboard and mouse. An Xbox-style or PlayStation pad works for movement, bites, and voice. |
| Account | A free itch.io account to download. Inside the game, sign-in is automatic. There is no password to make. |

## This is an early playtest

This build is a greybox. Expect missing polish, placeholder creatures, and bugs. Saves stay on your PC. A new upload can be a new version, and two versions cannot see each other's marsh. The host is the marsh: when they leave, everyone else is back on their own. Read `known-issues.md` before you promise a feature in a caption.

## Screenshots and GIFs to capture

Capture these from a Release player with MarshRun as the startup scene, at a window size friends will recognize. Caption the species screen honestly: moth is playable, mantis is not.

1. Species select: dragonfly, moth, and the mantis card (locked or Coming soon).
2. Nymph in a nursery patch, fish outside it, growth bar visible.
3. Nymph striking a tadpole, then hiding in reeds as the fish closes. A short GIF.
4. Instar card (keys 1 / 2 / 3 visible).
5. "Press E to climb the reeds and molt."
6. Adult dragonfly in flight: gold intercept marker, crosshair, food bar.
7. Scooping a fly or a wild moth. A short GIF of the catch.
8. Bird dive: red edge and the on-screen warning.
9. Better pond: "Hold E to lay your eggs," with a clutch line if you hunted past the quota.
10. Moth caterpillar on a leaf, and the pupate prompt.
11. Adult moth in a yellow flower, nectar bar and the four milestones. Include the purple rare bloom and the dark green host plant if they fit.
12. Combat: vitality bar, "Bite: Left click / F", a bite line ("You bit the moth"), and the hatch-protection countdown.
13. Two adults in frame, one vitality bar over the other player. A GIF of a bite and a Shift flee.
14. A mantis sitting in the reed thicket. Do not caption it as playable.
15. Life recap on the death screen, and the same block on the evolution screen.
16. Marsh panel: offline (Quick Play, Browse, Host, Join code) and in a private marsh (join code, voice toggles, "Voice: hold V to talk").
17. The "talking" tag over another player.
