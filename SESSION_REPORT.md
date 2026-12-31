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
| Final, everything included | 1171 of 1171 | same |

From 31 December the pass uses lean testing, as Alec asked: only the tests for changed code while working, the `Smoke` category (38 tests, a few seconds) before each merge, and the full suite once at the end. The rule is in `AGENTS.md` section 9.

Every pass was reviewed separately before it landed, and review findings were fixed first.

## Kept, cut, simplified

**Kept:** the dragonfly, playable mantis, juvenile stage and molt, growth stages, Apex territory, egg-laying, bloodline and morphs, one Instinct, birds, weather, day and night, hazards, online play, voice, and the Arena.

**Cut:** the creature editor and blueprints, part looks and part economy, loadouts, mid-run perks, Mutation Snap, mutation rerolls, extraction, gene pods, species unlocks, and Eco-Point totals on the marsh HUDs.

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

**Online.** Other players now see your real size and morph, also when they join late. `NetworkBuild.ProtocolRevision` is new and now 4. It keeps older builds out of a marsh they would misread. When two players reach the same fly together, only the first one the host hears from is fed; the other sees "Missed". The host also checks that the catcher is alive and near the fly. A mantis cannot grab a bug that another mantis holds.

**Found by the final review of the whole branch.** These were problems between the parts, and all are fixed:
- A dragonfly was told to lay eggs after 3 flies, which ended the life with no reward. Eggs now need an Apex Elder.
- Nothing could kill a mantis offline. Birds now hunt a player's mantis in the open. It is safe when it keeps still or hides.
- Birds could not reach lily pads. They can now.
- Every catch after the third flashed red and made birds angrier for the rest of the life. Both are gone.
- An offline mantis could not pause, and its time of day jumped at each molt.
- The Controls page ran over its Back button and missed keys. It is now grouped by species.
- Leave Marsh asks before it throws away a life.

**Saves.** A save file that is locked, broken or from a newer version is never overwritten without a copy. The main menu says so when a session cannot be saved.

**Dead code.** The part shop, mutation offers, account power tree, species unlock costs and life perks are gone. Old saves still load. A save that owned a power-tree upgrade banks slightly fewer Eco-Points, which buy nothing.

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
| 24 classes | 37 existing tests tagged `Smoke`; nothing else changed |

**Added:** BirdDiveRules, BirdMantisRules, CatchSweep, DodgeReflex, EggLayingRules, EncounterDensity, GrowthPacing, HitFeel, InterceptDash, InterceptLock, LifeEndRules, MantisStalk, MarshDayLoop, NetworkBuild, NpcMantisStrike, NpcRoam, PerchAlarmDirection, PreyRefill, PreySupply, PreyTier, RareCatchBonus, SaveSystemFile, SharedLook, SharedStageWait, SnapFlight, SpeciesSelect, StaminaReadout.

## Open questions for Alec

1. **Mantis endings.** Holding the territory adds to a mantis's bloodline, but its life goes on until it dies. Should it lay eggs too, or be able to end the life there?
2. **Mashing out of a grab.** The default 0.5 s hold cannot be mashed out of. I kept that. The alternative scales the presses with the hold, so 4 quick presses would escape it. Which do you want?
3. **Territory.** Are 60 s of defense and 10 s trips right? The circle usually holds no flies, so a dragonfly has to leave about twice to eat.
4. **Eco-Points.** Should they return for something, or be removed from saves later?
5. **Arena.** It still offers the moth, and its bugs no longer show the parts they picked (stats are unchanged). Keep it that way?
6. **Pacing.** The growth times assume an average dragonfly makes 6 catches a minute, 2 of them strikes, and one kill every 2 minutes. An average mantis makes one kill a minute. Do real players match that?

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
- Holding the center circle as a dragonfly: is there enough food in reach of a 10 s trip?
- Does the recap's 0.6 s guard feel slow?
- A host and a client on two machines.
- Is a bird hunting a mantis fair, at night above all? By day you have about a second to freeze; at night, half of that.
- Are perches now too dangerous?

## Known gaps

- The time of day jumps when you start or leave an online marsh.
- On a connection slower than about half a second, another player can still appear small and green for a moment.
- A mantis stands about 0.1 m above some small logs.
- Bloodline shimmer and scars show only to the player who has them.
- A mantis that starts a grab just as a bird calls cannot let go, and can only pounce away afterwards.

## Next

The backlog is done. Next is a playtest with the two lists below, then your answers to the open questions.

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
- [ ] In another life, claim and defend the territory. Your bloodline grows, and you play on.

**Mantis**
- [ ] Stalk in the reeds. Cover holds while you stalk, and drops when you walk.
- [ ] Pounce and grab a moth, then a dragonfly on a perch.
- [ ] Stand and stalk on a steep pond bank. You do not slide or hop.
- [ ] Walk in the open until a bird calls. Freeze or reach reeds and it loses you. Keep walking and it takes you.
- [ ] Press Esc. The marsh stops. Go on playing through a molt: the time of day and the weather do not jump.

**Ends of a life**
- [ ] Die, press R, and hatch. Nothing from the last life is left on screen.
- [ ] Abandon a life from the pause menu. The recap opens once.
- [ ] Press Leave Marsh while alive. It asks first.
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
- [ ] Play one Arena round. Every bug is visible from the first frame.
- [ ] Open the pause menu while online. The marsh keeps running.
- [ ] The host leaves. The client is told, and can play on alone.
