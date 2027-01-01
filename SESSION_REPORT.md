# Next pass: session report

The known gaps are fixed, other players' animation follows what really happened, the dragonfly and mantis have jointed legs and bending abdomens, and the HUD scales with the screen.

**No person has played this yet, and it has not run on two machines.** I checked poses and HUD screens in still pictures. Feel, motion and real online play still need you: see [What needs your playtest](#what-needs-your-playtest).

| | |
| --- | --- |
| Started from | `claude/procedural-animation` at `e8c0a3f` |
| Work | `claude/next-pass-jan` (pushed, unmerged, no pull request) |
| Tests | 1203 of 1203 EditMode, including 38 of 38 Smoke. Before: 1184 |
| Compile | 0 errors, the same 2 old CS0618 warnings |

Builds from this branch do not meet older builds online, because the network version went from 5 to 6.

## What changed

**The eight known gaps**

| Gap | Now |
| --- | --- |
| Time of day jumped online | Hosting and leaving keep your hour. Joining changes it once, to the host's hour |
| Another player looked small and green on a slow connection | They stay hidden until their real size and colours arrive, for at most 10 s |
| A mantis stood 0.1 m above small logs | It stands about 0.03 m above small logs and 0.06 m above the largest |
| Two Arena parts promised "+1 egg per clutch" | They say "No bonus in the Arena" |
| A mantis could not let go when a bird called | Press grab again to let go, or pounce to let go and leap away |
| The pacing log credited a late catch to the next strike | Each catch counts for its own strike |
| Eaten flies stayed away after long camping | They come back in another part of the marsh |
| Old evolution point values | Cleared from 7 prefabs and `MarshRun` |

**Other players' animation**
- A strike shows from the speed its owner already shares. The host shows the real catcher, and a client guesses at most one.
- A player who starves or gives up a life leaves a corpse. A bird carries its catch away, so that leaves none.
- Bugs that the host removes to save work now go only when no player is within 40 m, or after 20 s. Before, they could drop a false corpse near you.
- **Focus is still not shown to others.** Nothing that is already shared says who is focusing, and the brief ruled out new network variables.
- **A mantis that starves still vanishes** on other screens. What is shared cannot tell that death from an open menu.

**Legs and abdomens**
- The dragonfly's four walking legs have knees. They fold in flight, stand on a perch and close round prey. Its abdomen bends in four pieces. The front legs were separate already.
- The mantis's walking legs have knees, and each foot stands on the ground under it, slopes included. Its abdomen bends in three pieces.
- Wild mantises have walking legs for the first time.
- The new pieces are in `DragonflyStyleBSplit.fbx` and `MantisStyleBSplit.fbx`. The original models are unchanged. If a piece is missing, the old whole legs or abdomen show instead.

**Screen**
- HUD text, bars and badges now scale together. No in-play text is smaller than 11 pixels, apart from group names in the Controls list at 720p.
- Fixed overlaps: the dive warning on the clock, hatch protection on the egg prompt, combat messages on the "grabbed" card, and "New Seed" running off the marsh panel.
- The intercept marker has a dark outline. Its "out of reach" state is larger and brighter, because it was almost invisible at dusk. In pictures at noon and dusk over the pond, all four states show.
- Coloured and grey text was drawn much darker than the theme colours, so red warnings were hard to read. It now matches them.
- The pond label no longer slides behind the marsh panel.
- **Checked in pictures:** all of the HUD at 720p, and most of it at 2560x1440. At true 4K I saw only the marsh panel, the top-left bars and the "Life ended" card. The stamina bar, territory badge and dive warning still need a look at 4K.
- The Controls list shows "Let go of prey".

**Dead code.** I removed the unused plating and catch rules, and the recap fields from the extraction mode. Old saves still load.

## Decisions made without Alec

- **I worked in a separate checkout,** `C:\DragonflyGame\worktrees\next-pass`, because `C:\dragonfly-hunter` had uncommitted work. I did not change that work.
- **Joining snaps to the host's hour** instead of blending, so your sky always matches the night danger the host uses.
- **Letting go early is not free.** A bug that had begun to break loose cannot be grabbed again straight away. A press in the first 0.15 s of a hold is ignored, so hammering the button never drops prey.
- **A pounce that is still cooling down keeps the prey** instead of dropping it for nothing.
- **Wrong size for a moment, or hidden for a moment:** I chose hidden. A changed game that never sends its size could stay unseen for 10 s.
- **I left these models alone:** fly wings, dragonfly nymph parts and the fish body. The brief listed them as lower priority.
- **Text is brighter everywhere,** menus included, because the colour fix is in the shared theme.
- **No tuning changed:** pacing thresholds, strike overshoot and mantis timings are as they were.

## What needs your playtest

Use the existing lists: [single player](#play-mode-checklist-single-player), [host and client](#play-mode-checklist-host-and-client), and the short [animation list](#play-mode-checklist). Look at these as well:

- [ ] Grab a bug as a mantis and let go with grab, then with a pounce. Does either ever happen by accident?
- [ ] Walk a mantis over logs, rocks and steep banks. Do any feet reach too high or fold oddly?
- [ ] Perch a dragonfly on the ground, a lily pad, a reed tip and a slope. Do its feet meet the surface?
- [ ] Focus over bright water at noon and again at dusk. Can you read the marker?
- [ ] Host, then join from a second machine. Watch the hour, the other player's first moments, and their strikes and deaths.
- [ ] Camp in the center circle for several minutes, then leave. Do flies come back?

## Known limits

- On 16:10 and 4:3 screens, the "Marsh defended" notice can touch "Well fed" for 6 s, and at 4:3 the rare catch message can run under the marsh panel. 16:9 is clear.
- Other players' perched dragonflies stand level on slopes and wide on reed tips.
- A dead mantis can settle with its head partly in the ground.

## Next steps

1. Play the lists above and note anything that feels wrong.
2. Decide whether this branch can merge. It contains the focus pass and the animation pass too.
3. Then tune pacing, strike overshoot and mantis timings from what you felt and from the `[Pacing]` lines.

---

# Procedural animation: session report

The dragonfly, mantis, prey, juveniles and NPCs now move with code-driven animation. There are no Animator controllers, clips, or scene, prefab, material or model edits, and no new NetworkVariables.

**No person has played this yet, and it has not been seen on a second machine.** I checked poses in still frames rendered from Play mode, offline and as a host. Motion, feel and the client's view still need you: see the [Play-mode checklist](#play-mode-checklist).

| | |
| --- | --- |
| Started from | `claude/focus-dragonfly-pass` at `c59a0bb` |
| Work | `claude/procedural-animation` (pushed, unmerged, no pull request) |
| Tests | 1184 of 1184 EditMode, including 38 of 38 Smoke. Before: 1176 |
| Compile | 0 errors, the same 2 old CS0618 warnings |

The three workstreams were each reviewed separately. The two serious findings are fixed: distant wings seemed to freeze or crawl, and the mantis's hind feet walked underground. A last review of those fixes found two small problems, also fixed; that final edit was compile-checked but came after the test run. Smoke ran once, at the end, and not before each of the three local merges.

## What moves now

**Dragonfly.** Wings beat faster with speed and harder in a climb, with the front and back pairs out of step. The body leans into turns and pitches on climbs and dives, the abdomen sways and lags, and a hover shimmers.

- **Focus:** the head and body turn to the target and the wings tighten.
- **Strike:** a short squash, then a stretched body with swept wings.
- **Catch:** the front legs reach, the head snaps, then a carry pose and a chew.
- **Perch:** a flare, a settle, folded wings with an occasional twitch, and a burst on takeoff.

**Mantis.** Four legs step in alternating pairs, with a stride that follows ground speed. At rest it breathes with folded forelegs, tilts its head and flicks its antennae. The head follows the nearest prey or player in view. It rocks while stalking, and crouches, stretches and lands in a pounce. The rear-up, strike and clutch keep their exact timing.

**Prey and NPCs.** Flies blur and jitter, and moths beat slow and wide. NPC dragonflies and mantises use the same animation as players. Dead bugs curl, drop and shrink away, using at most 8 reused copies.

**Juveniles and molt.** Larvae and swimmers ripple as they move, and mantis nymphs walk. Wings unfurl at the end of the molt, inside the same 1.5 s.

**Distance.** Full animation up to 16 m, simpler steps up to 45 m, and only the wing beat beyond that. Nothing here moves the camera, so the Screen Shake setting is unaffected.

## What other players do not see

- **Focus** is not synced, so only the player who is focusing sees that pose.
- **A strike, a catch and a corpse** were guesses in this pass. The [next pass](#next-pass-session-report) made them follow what the game already shares.
- **On a client**, an NPC removed within 30 m can leave a corpse, because the client cannot tell removal from a kill. A moth killed within 8 m of a dragonfly or bird leaves none.

## Limits of this version

- Mantis legs had no knees here and stood on a flat plane. The next pass gave them knees and puts each foot on the ground under it.
- The mantis nymph's feet slide a little at full speed.
- Springtails are not animated.

## Blender splits needed

The next pass split the dragonfly's legs and abdomen and the mantis's legs and abdomen, and gave the NPC mantis walking legs. These are left:

| Model | Split needed | What it allows |
| --- | --- | --- |
| Fly | Left and right wings (now one flat plate) | A true wing beat |
| Dragonfly nymph | Head, abdomen, legs and wing pads (now one body and a jaw) | A nymph that crawls |
| Fish | A body that bends (now rigid, with a tail) | A swimming wave |

## Play-mode checklist

1. **Flight bank.** Fly, turn hard both ways, climb, dive and hover. The body should lean into the turn, and the wings should work harder in the climb.
2. **Intercept.** Focus a fly and strike. Look for the squash, swept wings, the grab and the chew.
3. **Perch.** Land and wait 10 seconds, then take off. Look for the flare, the folded wings and the burst.
4. **Mantis.** Walk, sprint and stalk, then pounce on flat ground and onto a slope. Feet should stay on flat ground, and the strike should read as it did before.
5. **Prey.** Watch a fly and a moth up close and from about 20 m, then kill an NPC bug and watch it drop.
6. **Juvenile.** Swim or crawl, then molt and watch the wings open.
7. **Host and client.** Watch the other player bank, strike, perch, walk and pounce. Then join a game already in progress: adults already there should not unfurl their wings.

If a movement is too strong or too weak, its size is set in code, in `DragonflyAnimator`, `MantisAnimator`, `FlyBuzz` or `MothFlutter`.

---

# Focus Pass: session report

Dragonfly Hunter is now a focused insect survival game built around the dragonfly's midair strike. The build-your-own-bug sandbox is gone from this branch and kept on an archive branch.

**Nothing here has been played by a person yet.** The code compiles and the EditMode tests pass, but feel, balance, on-screen layout and real online play are unchecked. Start with [Needs a playtest](#needs-a-playtest).

## Branches

| | |
| --- | --- |
| Started from | `claude/prestige-morphs-territory` at `c3370c3` |
| Work | `claude/focus-dragonfly-pass` (pushed, no pull request) |
| Sandbox archive | `archive/creature-sandbox-focus` at `c3370c3` |
| Untouched | `main`, `claude/prestige-morphs-territory`, `archive/creature-editor` |

## Test totals

| When | Passed | Compile |
| --- | --- | --- |
| Before | 1193 of 1193 | 0 errors, 2 old CS0618 warnings |
| After the cut | 1000 of 1000 | same |
| After the main pass | 1144 of 1144 | same |
| After the backlog and final review | 1171 of 1171 | same |
| After Alec's six answers | 1178 of 1178 | same |
| After removing evolution points | 1176 of 1176 | same |

From 31 December the pass uses lean testing, as Alec asked: only the tests for changed code while working, the `Smoke` category (38 tests, a few seconds) before each merge, and the full suite once at the end. The rule is in `AGENTS.md` section 9.

Every pass was reviewed separately before it landed, and review findings were fixed first.

## Alec's six answers, 31 December

1. **Mantis egg case.** An Apex Elder mantis that holds the territory can lay an egg case on a reed inside the circle: hold E or Y for 2 seconds. It completes the life as a dragonfly's eggs do, and adds to the bloodline once per life, even if the mantis also defended. It is optional. Only about 1 marsh in 6 grows reeds there, so each marsh now gets one extra reed near the middle, in the same place for everyone.
2. **Grab escape.** No change: the 0.5 s hold cannot be escaped.
3. **Territory.** Still 60 s of defense and 10 s trips. The circle is now a prey hotspot. While someone holds the crown, the host also sends flies there, at most 7 at a time out of about 21, and a moth every 15 s at most. The flies go home once eaten, so the rest of the marsh stays stocked.
4. **Eco-Points.** Removed from the game, the network messages, the logs and new saves. Old saves of every version still load, and the old data is dropped at the next save.
5. **Arena.** The moth is no longer a choice, and a host turns any request for one into a dragonfly. Nothing else changed.
6. **Pacing log.** The Editor and development builds write a `[Pacing]` line to the console every 60 s and at the end of each life. Release builds do not contain it. No tuning changed.

**Pacing target:** Apex Elder in about 20 to 25 minutes of good play. The current numbers predict about 16 minutes of adult life for an average dragonfly, so expect to tune once real logs exist.

**Evolution points (EP), removed afterwards.** This hidden counter bought nothing. Its genetic memory, the point bonus for a new lineage, went with it. Catches feed and grow you exactly as before. Old saves of every version still load, and the old values are dropped at the next save. The unused point values in prefabs and `MarshRun` were cleared in the next pass.

In a simulation of one crowned dragonfly that never leaves the circle:

| | Flies far away after 10 min | Flies eaten in 10 min |
| --- | --- | --- |
| Before | 3.9 | 23.7 |
| Now | 8.6 | 57.6 |

It survived a 60 s defense without starving in 98% of runs, up from 38%.

## Kept, cut, simplified

**Kept:** the dragonfly, playable mantis, juvenile stage and molt, growth stages, Apex territory, egg-laying, bloodline and morphs, one Instinct, birds, weather, day and night, hazards, online play, voice, and the Arena.

**Cut:** the creature editor and blueprints, part looks and part economy, loadouts, mid-run perks, Mutation Snap, mutation rerolls, extraction, gene pods, species unlocks, and Eco-Points.

**Simplified:** each species has one fixed look plus a morph. The menus go Species Select, Hatch (morph and Instinct), play. Moths are prey only.

## What changed

**Intercept.** The dash launches at 1.35x speed, holds, then brakes over 2 m, and still arrives when the marker said. It cannot be steered. The catch is swept along the path, so fast strikes no longer pass through prey. A miss has its own sound and text. The marker shows ready, busy, out of reach or no stamina. There is a stamina bar with notches per strike.

**Perching.** The alarm names the threat and points to it. A mantis's direction is rounded to 45 degrees and its distance is never shown.

**Mantis.** New stalk (Ctrl, C or LB). Reed cover now works for a mantis standing on the ground, which it never did before. An ambush has a wind-up of at least 0.25 s, with a pose and sounds that every player gets. The body no longer loses speed to friction, and stays grounded on steep banks.

**Camera and hits.** Hit-stops last 40 to 60 ms and never slow the clock online. The view widens a little with size, in dives and during strikes. There is a Screen Shake slider under Video.

**Prey.** Easy flies hold long straight lines, moths and the horsefly weave on a steady 1.5 s beat, and rivals sidestep a dash. Fly supply grows with the number of dragonflies, up to 48. In a simulation, flight time spent more than 8 s from any bug fell from 27% to 5%.

**Rare prey.** A rare fly now fills the stomach like two flies and gives 8 extra growth points. A rare juvenile prey counts as two meals toward the molt.

**Life.** The day loops every 9 minutes and nights raise bird threat to half its old peak. An average dragonfly should reach Prime in about 6 minutes and Apex in about 16. An Apex Elder can leave the territory for up to 10 s per trip without losing it. The recap shows stage, bloodline and new morphs, then the next life starts in under a second. A finished life can no longer be killed by a late hit.

**Scenes and prefabs.** No scene changed. `NpcDragonfly`, `NpcMantis` and `NpcMoth` each lost one component whose script was cut (`NpcPartLooks`).

**Wild mantises.** They now rear up for 0.35 s before they strike, and a dash slips it. They leave a dragonfly alone for 0.6 s after it lands, and they keep their cover while creeping. They now creep close enough to strike a resting bug; before, they stopped 1 m too far away and never struck. They stay out of the water.

**Online.** Other players now see your real size and morph, also when they join late. `NetworkBuild.ProtocolRevision` is new and now 5. It keeps older builds out of a marsh they would misread. When two players reach the same fly together, only the first one the host hears from is fed; the other sees "Missed". The host also checks that the catcher is alive and near the fly. A mantis cannot grab a bug that another mantis holds.

**Found by the final review of the whole branch.** These were problems between the parts, and all are fixed:
- A dragonfly was told to lay eggs after 3 flies, which ended the life with no reward. Eggs now need an Apex Elder.
- Nothing could kill a mantis offline. Birds now hunt a player's mantis in the open. It is safe when it keeps still or hides.
- Birds could not reach lily pads. They can now.
- Every catch after the third flashed red and made birds angrier for the rest of the life. Both are gone.
- An offline mantis could not pause, and its time of day jumped at each molt.
- The Controls page ran over its Back button and missed keys. It is now grouped by species.
- Leave Marsh asks before it throws away a life.

**Saves.** A save file that is locked, broken or from a newer version is never overwritten without a copy. The main menu says so when a session cannot be saved.

**Dead code.** The part shop, mutation offers, account power tree, species unlock costs and life perks are gone. Old saves still load.

## Switches

| Switch | Default |
| --- | --- |
| `MarshRunClock.ExtractionRunEnabled` (timed run) | off |
| `HatchQuirk.Enabled` (random stat quirk) | off |
| `BirdMantisRules.Enabled` (birds hunt player mantises) | on |

All reset to these at each Play.

## Test files

**Removed, because the system is gone:** AbdomenLoot, BlueprintPayload, BlueprintRunLoadout, CreatureBlueprint, CreatureBlueprintJson, CreatureBodyMeshBuilder, CreatureEditor (Animate, Paint, Polish, State, Store, Ux), ExtractionChannel, ExtractionZone, FastMolt, GenePod, GeneVault, LoadoutCheck, MoltHandoff, WornBugAnimator.

**Changed:**

| File | Why |
| --- | --- |
| FeelPassLarvaMolt | Quirks are off by default; both modes are tested |
| FeelPassCameraMantis | New size-measuring call; blueprint cases removed |
| JuvenilePacing | Perk pause and juvenile tint removed |
| RunAbandon | Gene samples and blueprints removed |
| PartsEvolutionService, PartCatalog | Levels, unlocks and loadouts removed |
| SaveSystemParse | Now checks that parts-era saves still load |
| MantisPlaceholderShape | Rename only |
| MantisGrabTiming, MantisCamouflage | Ambush wind-up is now 0.25 s |
| MantisGround | Extra cases for slopes and ledges |
| StillnessTracker | Players and wild mantises keep cover while stalking or creeping; players refill after 0.25 s |
| ApexTerritory | A crowned Elder may leave for 10 s |
| LifeRecapTracker | New growth thresholds and recap fields |
| NightThreatRules, BloodlineStore | Cases added |
| NpcAiFixtures | Helper gained an attacker speed |
| SpeciesSelect | Unlock checks removed with the unlock system |
| MantisHudText, SnapFlight | New arguments; same rules |
| BirdPreyChoice | Birds do hunt mantises now, so that check is gone |
| NpcAiTransition | Case added: a wild mantis reaches resting prey |
| LifeScore, now LifeStatsAccumulator | Point and score checks removed with Eco-Points; the rest kept |
| PvpReward, PvpCombatConfig, MantisGrabStrikes, SessionLog, PlaytestStats, PartEffectRules | Eco-Point checks removed. PvpReward lost its assist test and PartEffectRules its extra-egg test, because those rules only paid points |
| HawkEyesTradeOff | One constant moved |
| ArenaMatch, ArenaBuildMode | Players pick a mantis where they picked a moth |
| SaveSystemFile | The old-save test now also covers evolution points, for all four save versions |
| SaveSystemParse, RunAbandon, RareCatchBonus, MantisNymphHunt | Point checks removed. The starting-bonus cap test and the negative-bonus test are gone with their rules |
| LineageIdentity | Uses other saved values as samples |
| 24 classes | 37 existing tests tagged `Smoke`; nothing else changed |

**Added:** BirdDiveRules, BirdMantisRules, CatchSweep, DodgeReflex, EggLayingRules, EncounterDensity, GrowthPacing, HitFeel, InterceptDash, InterceptLock, LifeEndRules, MantisStalk, MarshDayLoop, NetworkBuild, NpcMantisStrike, NpcRoam, PerchAlarmDirection, PreyRefill, PreySupply, PreyTier, RareCatchBonus, SaveSystemFile, SharedLook, SharedStageWait, SnapFlight, SpeciesSelect, StaminaReadout, TerritoryStock.

## Open questions for Alec

None. All earlier questions are answered above.

## Needs a playtest

**Dragonfly**
- Does the launch feel like a strike, and is 2 m of overshoot right?
- Can you read the marker against bright water and at dusk?
- Are easy flies now too easy? Can you predict a moth and a horsefly?
- Do flies visibly pop in when you turn quickly?
- Do the perch arrows make perching too safe?

**Mantis**
- Walk and sprint should feel faster, because friction no longer eats about 1.2 m/s.
- Stand, stalk and pounce on steep pond banks, facing up, down and across.
- Is 0.25 s enough warning for the victim, especially online?
- Is a wild mantis's 0.35 s rear-up easy to see and fair? Are wild mantises still a threat to something flying past?
- Pouncing with S held goes backward. Is that wanted?

**Everything else**
- Screen layout at 720p and 4K: stamina bar, territory badge, dive warning, controls list.
- Hit-stop strength, crunch volume, and Screen Shake at 0%.
- Is the gold flash on a kill clear, and is rare prey worth chasing?
- Holding the center circle: is there enough food for a dragonfly and for a mantis, and is it too good a place to stay? Are the far ends of the marsh still stocked afterwards?
- Is the egg reed easy to find, is it clear that laying ends the life, and is a 2 s hold right?
- Does the recap's 0.6 s guard feel slow?
- A host and a client on two machines.
- Is a bird hunting a mantis fair, at night above all? By day you have about a second to freeze; at night, half of that.
- Are perches now too dangerous?

## Known gaps

- Unity plans to drop the symbol that puts the pacing log in development builds in version 6000.8. The file says what to use then.
- The other gaps first listed here are fixed. See the [next pass](#next-pass-session-report).
- Bloodline shimmer and scars show only to the player who has them.

## Next

Next is a playtest with the two lists below. Keep the `[Pacing]` lines from the console: they show whether Apex Elder takes the 20 to 25 minutes you want.

## Play-mode checklist: single player

Open `MarshRun`, press Play, and stay offline. About 20 minutes.

**Dragonfly**
- [ ] Hatch with a morph. The nymph and the adult both wear it.
- [ ] Molt within about a minute, then catch an easy fly with a strike. The launch, the catch and the sound feel like one hit.
- [ ] Miss on purpose. You can tell why: too early, too far, or no stamina.
- [ ] Empty the stamina bar, then rest on a perch. It fills fast, and the edge arrows point at real danger.
- [ ] Land near a wild mantis and stay. It rears up, then takes you, and the recap says "Snatched off your perch by a praying mantis".
- [ ] Do it again and dash when it rears up. You get away.
- [ ] Land right in front of a mantis that is already rearing up. You are bitten, not killed outright by the snatch.
- [ ] Reach Prime and Apex Elder. You are visibly bigger each time.
- [ ] Rest on a lily pad and on a log until a bird comes. You have time to leave, and the bird does not enter the ground or water.
- [ ] Before Apex Elder, nothing on screen asks you to lay eggs. As an Apex Elder, lay them. The recap opens once, and the next life starts clean.
- [ ] In another life, claim and defend the territory without leaving. Flies keep coming and none appears in view. Your bloodline grows, and you play on.
- [ ] Then fly to both ends of the marsh. There are still flies.

**Mantis**
- [ ] Stalk in the reeds. Cover holds while you stalk, and drops when you walk.
- [ ] Pounce and grab a moth, then a dragonfly on a perch.
- [ ] Stand and stalk on a steep pond bank. You do not slide or hop.
- [ ] Walk in the open until a bird calls. Freeze or reach reeds and it loses you. Keep walking and it takes you.
- [ ] Press Esc. The marsh stops. Go on playing through a molt: the time of day and the weather do not jump.
- [ ] As an Apex Elder, claim the territory. A marker leads to the egg reed. Let go early or get hit: the hold resets.
- [ ] Lay the egg case. The recap opens once and your bloodline grows once, even if you defended first.

**Ends of a life**
- [ ] Die, press R, and hatch. Nothing from the last life is left on screen.
- [ ] Abandon a life from the pause menu. The recap opens once.
- [ ] Press Leave Marsh while alive. It asks first.
- [ ] The console shows a `[Pacing]` line each minute and one per life end, with the right cause. Pausing adds no time.
- [ ] Load an old save. Your generation and species are right.
- [ ] Quit at the recap, start again, and press Continue. The next generation hatches.

## Play-mode checklist: host and client

Use two built players on two PCs, or **Window > Multiplayer > Multiplayer Play Mode**. Host in one, join in the other. Swap roles and repeat the first four.

- [ ] The client molts while wearing a morph. The host never sees a small or default-coloured body first.
- [ ] The client grows a stage. The host sees it get bigger.
- [ ] A client who is an Apex Elder disconnects and rejoins the same life. It appears at full size at once.
- [ ] Join late, with a grown player already in the marsh. Its size and colours are right from the start.
- [ ] A mantis player winds up near a dragonfly player. The dragonfly sees and hears it, and a dash slips it, in both directions.
- [ ] Two mantis players grab the same dragonfly. The second one misses.
- [ ] A mantis player on the client is hunted by a bird. It gets the warning in time to hide.
- [ ] A mantis player grabs the other player. The GRABBED card offers mashing only when mashing can work.
- [ ] An orchid mantis and a green mantis in the same fern look equally dim.
- [ ] As the client, catch flies slowly, then with strikes. Food and growth rise once per fly, with no delay you notice. **Do this one first.**
- [ ] Both players go for the same fly, several times. Only one is fed, and the other sees "Missed".
- [ ] Kill, die and respawn on both machines. No frozen bodies, no leftover text.
- [ ] Each player kills a bug. The killer gets one gold flash; the victim gets none of it.
- [ ] Both see the same time of day and the same weather.
- [ ] Two Apex Elders contest the territory. Only one holds the crown, and both screens agree.
- [ ] A mantis on the client claims the territory. Prey arrives, and it can lay its egg case. The host sees the body go.
- [ ] Hold E at the reed with the pause menu open. No eggs are laid.
- [ ] Play one Arena round. The lobby offers only the dragonfly and the mantis, with a mouse and with a gamepad. Every bug is visible from the first frame.
- [ ] Open the pause menu while online. The marsh keeps running.
- [ ] The host leaves. The client is told, and can play on alone.
