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

From 31 December the pass uses lean testing, as Alec asked: only the tests for changed code while working, the `Smoke` category (37 tests, a few seconds) before each merge, and the full suite once at the end. The rule is in `AGENTS.md` section 9.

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

**Wild mantises.** They now rear up for 0.35 s before they strike, and a dash slips it. They leave a dragonfly alone for 0.6 s after it lands, and they keep their cover while creeping.

**Online.** Other players now see your real size and morph, also when they join late. `NetworkBuild.ProtocolRevision` is new and now 3. It keeps older builds out of a marsh they would misread. When two players reach the same fly together, only the first one the host hears from is fed; the other sees "Missed".

**Dead code.** The part shop, mutation offers, account power tree, species unlock costs and life perks are gone. Old saves still load. A save that owned a power-tree upgrade banks slightly fewer Eco-Points, which buy nothing.

## Switches

| Switch | Default |
| --- | --- |
| `MarshRunClock.ExtractionRunEnabled` (timed run) | off |
| `HatchQuirk.Enabled` (random stat quirk) | off |

Both reset to off at each Play.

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
| 24 classes | 37 tests tagged `Smoke`; nothing else changed |

**Added:** CatchSweep, DodgeReflex, EncounterDensity, GrowthPacing, HitFeel, InterceptDash, InterceptLock, LifeEndRules, MantisStalk, MarshDayLoop, NetworkBuild, NpcMantisStrike, NpcRoam, PerchAlarmDirection, PreyRefill, PreySupply, PreyTier, RareCatchBonus, SharedLook, SharedStageWait, SnapFlight, SpeciesSelect, StaminaReadout.

## Open questions for Alec

1. **Mantis endings.** A mantis can finish a life only by holding the territory. Should it also lay eggs?
2. **Mashing out of a grab.** The default 0.5 s hold cannot be mashed out of. I kept that. The alternative scales the presses with the hold, so 4 quick presses would escape it. Which do you want?
3. **Territory.** Are 60 s of defense and 10 s trips right?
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

Step-by-step lists for single player and for host and client are in [playtest-checklist.md](docs/playtest/playtest-checklist.md).

## Known gaps

- The time of day jumps when you start or leave an online marsh.
- On a connection slower than about half a second, another player can still appear small and green for a moment.
- A mantis stands about 0.1 m above some small logs.
- Bloodline shimmer and scars show only to the player who has them.
- The host trusts a client that says it is close to a fly. A cheater could use that.

## Next

The backlog is in progress. This section and the totals above are updated as items land.
