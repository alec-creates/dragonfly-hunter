# Dragonfly Hunter: Spore-Style Parts Evolution (design source)

> **Archived. This is not the current design.** The parts and creature-editor sandbox was cut in favour of a focused survival game. Its last working code is on the `archive/creature-sandbox-focus` branch, and the freeform editor is on `archive/creature-editor`. Do not build from this page. See [SESSION_REPORT.md](../../SESSION_REPORT.md) for the current direction.

Source page: https://cursor.com/canvas/store-328f86d1-a7cb-4f2f-a9a8-a7e48b0f96ce/2eef0bff-fcee-42ad-922d-3b1b6b8caf65
The content below is the page source (JSX tables/lists). All numbers are tuning proposals.

```jsx
import { Page, Section, Text, Table, TableOfContents, BulletList, NumberedList, Steps, Callout, CodeBlock, Properties } from "grok/canvas";

export default function App() {
  return (
    <Page
      title="Dragonfly Hunter: Spore-Style Parts Evolution"
      summary="Design for building your bug from species parts: level a species to unlock its parts, then mix them onto any bug through a simple slot screen first and a freeform Spore-style editor later."
      width="wide"
    >
      <TableOfContents items={[
        { label: "Overview", id: "overview" },
        { label: "What exists in the code today", id: "existing" },
        { label: "Core loop: species levels and unlocks", id: "loop" },
        { label: "Body slots", id: "slots" },
        { label: "Parts by species", id: "parts" },
        { label: "Rules: fit, budget, and base species", id: "rules" },
        { label: "Balance for PvP and the Arena", id: "balance" },
        { label: "Multiplayer and saves", id: "multiplayer" },
        { label: "Visuals and art scope", id: "visuals" },
        { label: "UI: slot screen now, Spore editor later", id: "ui" },
        { label: "Phased build plan", id: "phases" },
        { label: "Open questions", id: "questions" },
      ]} />

      <Section heading="Overview" id="overview">
        <Text>Every bug is a base species plus one part per body slot. Playing a species earns that species evolution levels, and each level unlocks some of its parts. Unlocked parts can go on any bug whose body fits them, so a Dragonfly can carry Moth Night Vision Eyes or Silent Wings or, later, Mantis forelegs for a grab. Each part brings a gain and a cost in weight, energy, noise, or visibility, which keeps hybrids interesting instead of strictly better.</Text>
        <Callout lead="Scope">The first playable version is a clean slot screen: pick one part per slot before spawning. The freeform Spore-style creature editor is on the back burner and comes last (Phase D). All numbers below are starting proposals for tuning.</Callout>
      </Section>

      <Section heading="What exists in the code today" id="existing">
        <Table
          columns={["Area", "Current state on main", "Use for parts"]}
          rows={[
            ["Species", "`SpeciesCatalog`: Dragonfly and Moth start unlocked; Praying Mantis unlocks for 60 Eco-Points. Each species has base stat bonuses, a role, and prey rank (Moth 10, Dragonfly 20, Mantis 30).", "The base species stays the foundation; parts layer on top."],
            ["Stats", "`Stat` enum: FlySpeed, DartCooldown, TargetRange, AimAssist, CatchRadius, HungerDrain, BirdDetect, FishSight, FoodPerFly, nymph stats, and more. `StatModifier` is a percentage change.", "Reuse for part effects; add Noise, Visibility, and NightVision."],
            ["Eco-Points", "`LifeScoreRules` scores each life (time alive, stage reached, instars, damage, eggs). `LifeEssenceRules` pays per finished life by role, plus milestones and eggs.", "Feed per-species evolution XP."],
            ["Old upgrades", "`EvolutionCatalog` has tiered parts (Eyes, Wings, Jaws, Legs, 3 tiers) and mutations. Their picks were removed from the recap.", "Source of part ideas and ids; replaced by the new part catalog."],
            ["Power tree", "`SpeciesPowerTree` has permanent stat and cosmetic nodes per species, including cosmetic patterns.", "The cosmetic patterns become Coloration options."],
            ["Saves", "`SaveSystem.CurrentVersion = 2`, versioned JSON, bad files copied aside, missing fields default safely.", "Add part unlocks and builds in version 3."],
          ]}
        />
      </Section>

      <Section heading="Core loop: species levels and unlocks" id="loop">
        <Steps steps={[
          { title: "Live a life as one species", detail: "Nymph or larva, then adult, until death or a successful egg lay." },
          { title: "Earn evolution XP for that species", detail: "The species you played gets XP equal to the Eco-Points that life scored. Eco-Points themselves are unchanged and still buy species unlocks." },
          { title: "Level up the species", detail: "XP fills the species' evolution levels. A small line on the recap card shows progress, for example \"Moth Lv 2: Night Vision Eyes unlocked\", without bringing back the old upgrade menu." },
          { title: "Unlock parts", detail: "Each level unlocks one or two parts of that species. Unlocks are permanent on the account and survive lineage death." },
          { title: "Build the next bug", detail: "At the start of the next life, pick a species, then pick parts in the slot screen, then spawn." },
        ]} />
        <Table
          columns={["Evo level", "XP needed (total)", "Rough lives", "Unlocks"]}
          rows={[
            ["1", "0", "Start", "That species' default parts on its own body"],
            ["2", "60", "2–3", "First signature part (for example Moth Night Vision Eyes)"],
            ["3", "160", "5–7", "Second part, often a trade-off part"],
            ["4", "320", "10–13", "Third part or a Coloration"],
            ["5", "540", "17–22", "Signature ability part (for example Mantis Raptorial Forelegs)"],
          ]}
        />
        <BulletList items={[
          "Lineage and generations: each generation is one life, so a long lineage levels its species steadily. Switching species at a new lineage spreads unlocks across species.",
          "Cross-species incentive: to get Moth parts you have to live as a Moth, which gives the forager playstyle a reason to be played.",
          "Milestones: first time you meet a species milestone (for example Moth Found Rare Bloom), add a small XP bonus to that species.",
          "Arena matches do not grant evolution XP, so nobody farms unlocks in the test mode.",
        ]} />
      </Section>

      <Section heading="Body slots" id="slots">
        <Table
          columns={["Slot", "Controls", "Notes"]}
          rows={[
            ["Wings", "Flight speed, dart, flight noise, hover", "Two pairs on flyers; optional on Mantis, which flies poorly."],
            ["Mouth", "Bite damage, feeding, nectar", "Jaws, proboscis, or mandibles."],
            ["Forelegs", "Grab, strike reach, catch radius", "Raptorial forelegs are the Mantis signature."],
            ["Eyes", "Target range, aim assist, night vision", "Compound eyes of different sizes."],
            ["Abdomen / tail", "Energy reserve, egg capacity, balance", "Affects hunger drain and turning."],
            ["Coloration", "Visibility to birds, fish, and players", "A look plus a small gameplay ability, like every other part."],
          ]}
        />
      </Section>

      <Section heading="Parts by species" id="parts" caption="Percentages are proposed starting values. Noise is how far away other players and NPCs can hear you; Visibility is how far away they can spot you. Cx is complexity cost toward the budget of 6; default parts cost 0. All parts fit any body unless noted.">
        <Callout lead="Design principle">Every part has a visible look and a gameplay ability, so you can read a bug's build by looking at it. That includes each species' default parts: the defaults are a real choice, not a blank starting point.</Callout>
        <Section heading="Dragonfly: speed and aerial hunting">
          <Text>Default parts: a fast, balanced aerial hunter with a constant wing buzz.</Text>
          <Table
            columns={["Default part", "Slot", "Look", "Advantage", "Disadvantage"]}
            rows={[
              ["Clear Wings", "Wings", "Long, clear, veined wings", "+6% FlySpeed, good hover", "Loud buzz: +15% Noise"],
              ["Compound Eyes", "Eyes", "Big round eyes covering most of the head", "Wide view, +8% TargetRange", "No dark vision"],
              ["Hunter Jaws", "Mouth", "Short, strong jaws under the head", "+10% bite damage", "Cannot feed on nectar"],
              ["Basket Legs", "Forelegs", "Spiny legs held forward like a basket", "+15% CatchRadius", "Slight drag: −2% FlySpeed"],
              ["Slender Abdomen", "Abdomen", "Long, thin, straight abdomen", "Quick turns", "Small energy reserve"],
              ["Blue Sheen", "Coloration", "Blue-green metallic sheen", "−10% FishSight over water", "+10% Visibility in open sunlight"],
            ]}
          />
          <Text>Unlockable parts: speed, sharp strikes, and spotting prey.</Text>
          <Table
            columns={["Part", "Slot", "Level", "Look", "Ability", "Trade-off", "Cx"]}
            rows={[
              ["Speedy Wings", "Wings", "2", "Narrow, swept-back wings with a pointed tip", "+18% FlySpeed", "+20% HungerDrain, wider turns (less control)", "2"],
              ["Hawk Eyes", "Eyes", "2", "Sharper, angled, hawkish eyes with a brow ridge", "Indicators point to nearby rarer prey", "−5% AimAssist on common prey, +5% Visibility", "1"],
              ["Razor Wings", "Wings", "3", "Edged, metallic wings with a silver leading edge", "Dashing through a bug deals damage", "−8% FlySpeed from weight, +10% Noise", "3"],
              ["Snapping Jaws", "Mouth", "3", "Wide, toothed jaws", "+15% bite damage on the first bite after a dart", "+5% weight", "2"],
              ["Gripping Legs", "Forelegs", "4", "Hooked, bristled legs", "Catch holds 0.5 s longer before prey escapes", "−5% turn speed", "2"],
              ["Fuel Abdomen", "Abdomen", "4", "Thicker abdomen with amber bands", "−12% HungerDrain", "−5% turn speed", "1"],
              ["Iridescent Veins", "Coloration", "4", "Violet veins along the wing edges", "Birds hesitate 0.3 s before diving at a shimmer", "+10% Visibility to players in sunlight", "1"],
            ]}
          />
        </Section>
        <Section heading="Moth: camouflage, dust, night vision, quiet flight">
          <Text>Default parts: a quiet, slow forager that is hard to spot but easy to catch.</Text>
          <Table
            columns={["Default part", "Slot", "Look", "Advantage", "Disadvantage"]}
            rows={[
              ["Scaled Wings", "Wings", "Broad, soft, powdery wings", "−25% Noise, gentle glide", "−6% FlySpeed"],
              ["Soft Eyes", "Eyes", "Round, dark, velvety eyes", "Slightly better sight at dusk", "−5% TargetRange in bright daylight"],
              ["Coiled Proboscis", "Mouth", "Curled tube under the head", "Feeds on nectar, +15% FoodPerFly", "Weak bite: −15% bite damage"],
              ["Clinging Legs", "Forelegs", "Thin legs with tiny hooks", "Perch on plants and blooms without slipping", "−10% CatchRadius"],
              ["Fuzzy Abdomen", "Abdomen", "Plump, furry abdomen", "−8% HungerDrain", "Slow turns"],
              ["Mottled Brown", "Coloration", "Brown and tan mottling", "−15% Visibility while perched", "+5% Visibility while flying fast"],
            ]}
          />
          <Text>Unlockable parts: stealth, night sight, and escape tools.</Text>
          <Table
            columns={["Part", "Slot", "Level", "Look", "Ability", "Trade-off", "Cx"]}
            rows={[
              ["Night Vision Eyes", "Eyes", "2", "Eyes turn glowing green", "See better in dark areas: lifts darkness and fog at dusk and at night", "−8% TargetRange in daylight", "2"],
              ["Silent Wings", "Wings", "2", "Fringed wing edges like feathers", "−40% Noise", "−10% FlySpeed, slower dart recharge", "2"],
              ["Scale Dust Legs", "Forelegs", "3", "Legs dusted with pale scales", "When hit, drop dust that slows the attacker's lock for 2 s (20 s cooldown)", "+10% weight", "2"],
              ["Long Proboscis", "Mouth", "3", "Long uncoiled proboscis", "Feed from blooms while hovering out of reach", "No bite at all", "1"],
              ["Pollen Abdomen", "Abdomen", "4", "Abdomen flecked with yellow pollen", "+1 egg per clutch", "+5% Visibility", "1"],
              ["Bark Camo", "Coloration", "4", "Grey bark pattern with cracks", "−20% Visibility while perched or slow", "+5% Visibility while darting", "1"],
              ["Luna Eyespots", "Coloration", "5", "Pale eyespots on the wings", "Birds hesitate 0.5 s before diving", "+10% Visibility to players", "2"],
            ]}
          />
        </Section>
        <Section heading="Mantis: raptorial forelegs, ambush, head swivel (Phase C)">
          <Text>Default parts: a patient ambusher, strong up close and slow in the air.</Text>
          <Table
            columns={["Default part", "Slot", "Look", "Advantage", "Disadvantage"]}
            rows={[
              ["Folded Wings", "Wings", "Short wings folded flat on the back", "−10% HungerDrain, quiet", "−12% FlySpeed"],
              ["Triangle Eyes", "Eyes", "Wide-set eyes on a triangular head", "+10% side awareness", "−5% TargetRange straight ahead"],
              ["Cutting Mandibles", "Mouth", "Sharp, angled mandibles", "+12% bite damage", "+4% weight"],
              ["Grasping Forelegs", "Forelegs", "Folded, spined forelegs held like prayer", "+12% strike reach, short grab of 0.5 s", "Slow to recover after a miss"],
              ["Leaf Abdomen", "Abdomen", "Flat, leaf-shaped abdomen", "+1 egg per clutch", "−5% turn speed"],
              ["Leaf Green", "Coloration", "Plain leaf green", "−15% Visibility in reeds while still", "No benefit in open air"],
            ]}
          />
          <Text>Unlockable parts: grabs, awareness, and ambush patience.</Text>
          <Table
            columns={["Part", "Slot", "Level", "Look", "Ability", "Trade-off", "Cx"]}
            rows={[
              ["Swivel Head", "Eyes", "2", "Tall head on a visible thin neck", "+25% side and rear awareness, +10% TargetRange", "+5% Noise from head movement", "1"],
              ["Gliding Wings", "Wings", "3", "Long, broad wings held open", "Glide from height without flapping, −10% HungerDrain", "−8% FlySpeed, poor hover", "1"],
              ["Raptorial Forelegs", "Forelegs", "3", "Long, spiked forelegs with hooked tips", "Grab: hold a smaller or equal bug for 1 s, +16% strike reach", "−10% FlySpeed, grab breaks if you take a hit", "3"],
              ["Crushing Mandibles", "Mouth", "4", "Heavy, blocky mandibles", "+20% bite damage", "+8% weight", "2"],
              ["Reed Abdomen", "Abdomen", "4", "Armored abdomen with ridged plates", "Survive the first predator hit each stage", "+10% weight", "2"],
              ["Lichen Shell", "Coloration", "4", "Pale green lichen blotches", "−20% Visibility while still", "No benefit while moving", "1"],
            ]}
          />
        </Section>
      </Section>

      <Section heading="Rules: fit, budget, and base species" id="rules">
        <Table
          columns={["Rule", "Proposal"]}
          rows={[
            ["One part per slot", "Every slot always holds exactly one part, defaulting to the base species' own default part."],
            ["Fit by body type", "Each part lists the body types it fits. Most fit all; heavy Mantis parts cost extra complexity on small bodies."],
            ["Complexity budget", "Each unlockable part has a complexity of 1–3 (Cx in the parts tables). A bug's total is capped (start at 6). Default parts cost 0, so a pure species is always legal."],
            ["Look and ability", "Every part, default or unlocked, has a distinct visible look and a gameplay ability with a trade-off. No part is purely cosmetic or purely statistical."],
            ["Foreign part cap", "At most 2 parts from other species in the first version, so hybrids stay readable."],
            ["Base species matters", "Diet, life goal, prey rank, life stages, and base stats come from the species. Parts never change what you eat or who can eat you."],
            ["Ability ownership", "Signature abilities (Mantis grab, Moth dust) come only from their part, at reduced strength on a foreign body (about 75%)."],
            ["Stat floor", "Stacked penalties never push a stat below 20% of base, matching the existing `Traits` floor."],
          ]}
        />
      </Section>

      <Section heading="Balance for PvP and the Arena" id="balance">
        <BulletList items={[
          "Sidegrades, not upgrades: every non-default part has at least one cost, so the best build depends on playstyle.",
          "Anti-snowball: unlocks add options, not raw power. A new player on default parts stays competitive with a veteran using a full hybrid.",
          "Catch-up: players on a losing streak or new to a marsh could get a small temporary XP boost, never a stat boost.",
          "Readability: every part changes the model's look, so opponents can tell what any bug can do, hybrid or not.",
          "Defaults stay viable: each default part has its own advantage, so a fresh bug is never simply worse, only different.",
        ]} />
        <Table
          columns={["Arena option", "How it works", "Best for"]}
          rows={[
            ["Presets", "Pick from a few fixed builds per species (Speed, Stealth, Brawler).", "Quick, fair tests with friends"],
            ["Normalized", "All parts available to everyone, same complexity budget, no progression used.", "Testing balance of parts"],
            ["Own build", "Use your marsh build and unlocks.", "Showing off progression"],
          ]}
        />
        <Text>Default the Arena to Presets or Normalized through a lobby setting the host picks. Arena builds are validated by the same rules as marsh builds.</Text>
      </Section>

      <Section heading="Multiplayer and saves" id="multiplayer">
        <BulletList items={[
          "The host owns builds. A client sends its chosen species and part ids when it requests a spawn; the host checks unlocks, fit, budget, and foreign cap against its record of that player's account.",
          "An invalid build is replaced with the species' default parts, and the reason is logged through `SessionLog`. The player is told which part was rejected.",
          "Builds replicate as ids only: base species id plus one part id per slot (a few bytes). Each client looks up the prefab locally; no meshes are sent.",
          "Unlocks live on the player's own machine for now, like Eco-Points. Since there is no dedicated server, a modified client could claim unlocks; acceptable for a friends playtest, revisit later.",
          "Builds lock at spawn and can only change at the start of a new life.",
        ]} />
        <Properties items={[
          { label: "Save version", value: "Bump `SaveSystem.CurrentVersion` from 2 to 3" },
          { label: "Account data", value: "Per-species evolution XP, unlocked part ids" },
          { label: "Lineage data", value: "Last chosen build per species (part ids per slot)" },
          { label: "Old saves", value: "Missing fields default to level 1 and default parts; unknown part ids fall back to the default part for that slot" },
        ]} />
      </Section>

      <Section heading="Visuals and art scope" id="visuals">
        <BulletList items={[
          "Each body has empty attachment sockets: WingRoot L/R, Mouth, Foreleg L/R, Eye L/R, AbdomenTip. Parts are small prefabs parented to a socket.",
          "Share rigs where possible: one flyer rig for Dragonfly and Moth, one crawler rig for Mantis, so part animations are reused.",
          "Recolors are material swaps or tints, not new meshes, which makes Coloration nearly free.",
          "Looks must read at gameplay distance: eye color or shape, wing edge and texture, and body patterns are the main cues. Eye glow (Night Vision Eyes) stays subtle and matches the clean art style.",
          "Start with 2–3 parts per species, simple low-poly shapes that read clearly from gameplay distance.",
          "Paired parts (wings, legs, eyes) are one prefab with a mirrored copy, so they count as one part.",
        ]} />
      </Section>

      <Section heading="UI: slot screen now, Spore editor later" id="ui">
        <Section heading="First version: slot screen">
          <Text>Lives on Species Select, after picking the species and before spawning. It follows the current menu flow (Main Menu, Play, recap if pending, Species Select, spawn) and the same screen-state owner, so it never overlaps another screen.</Text>
          <BulletList items={[
            "Slot list: one row per slot with the equipped part name.",
            "Part choices: parts for the selected slot; locked parts are dimmed with \"Moth Lv 3\" style unlock hints.",
            "Preview: a slowly turning bug that shows each part's look, the selected part's ability and trade-off, and the complexity meter.",
            "Buttons: Reset to Default, Back, Spawn. Clean, simple styling to match Settings and Species Select.",
          ]} />
        </Section>
        <Section heading="Later: Spore-style editor (Phase D)">
          <BulletList items={[
            "Drag parts onto the body and place them freely along the body, not only in fixed slots.",
            "Scale, rotate, and mirror parts; multiple copies of a part.",
            "Live stat preview and a complexity budget that grows with evolution level.",
            "Save and name builds, share build codes with friends.",
          ]} />
        </Section>
      </Section>

      <Section heading="Phased build plan" id="phases" caption="Claude Code builds every phase locally in the Unity project.">
        <Table
          columns={["Phase", "Work", "Done when"]}
          rows={[
            ["A: Data and rules", "Pure C# in `Assets/Scripts/Core`: part catalog with look id, ability and trade-off for every part including species defaults, slot and fit rules, species evolution XP and levels, unlock progression, build validation, stat aggregation, save version 3, EditMode tests.", "Tests pass; no scenes or UI touched."],
            ["B: Slot screen and first parts", "Slot screen on Species Select showing each part's look, ability and trade-off; 2–3 parts each for Dragonfly and Moth (Night Vision Eyes, Hawk Eyes, Speedy Wings, Razor Wings) with visible placeholder looks on sockets, host validation and id replication, recap progress line.", "Two players see each other's parts; builds survive reload."],
            ["C: More parts and Mantis", "Remaining starter parts, Mantis playable with its parts, Arena presets and normalized mode.", "Friends can test hybrids in the Arena."],
            ["D: Freeform editor", "Spore-style placement, scaling, saved and shared builds.", "Back burner until A–C feel good."],
          ]}
        />
        <CodeBlock>{'Phase A prompt for Claude Code:\nIn Assets/Scripts/Core (pure C#, no scenes/UI/prefabs), add the parts evolution data and rules from the Spore-Style Parts Evolution design: a PartCatalog where every part (including each species\' default part for every slot) has a look id, a gameplay ability (stat modifiers and/or an ability hook such as night vision, rare-prey indicators, dash damage), trade-offs, plus slots, source species, unlock level, complexity and fit, per-species evolution XP and levels from finished-life Eco-Points, permanent unlocked part ids on the account, build validation (one part per slot, fit, complexity budget 6, max 2 foreign parts, unlock check, default fallback), stat aggregation on top of species base stats with the 20% floor, and save version 3 with safe defaults for old saves. Add EditMode tests. Follow AGENTS.md, branch off main, commit, push, and tell me the branch name. Do not merge until I say.'}</CodeBlock>
      </Section>

      <Section heading="Open questions" id="questions">
        <NumberedList items={[
          "Should evolution XP equal the life's Eco-Points, or be earned separately from milestones and playtime?",
          "Can Mantis parts unlock before Mantis is playable, or only once Mantis returns?",
          "Should a Moth be able to bite with Dragonfly jaws, making a forager a fighter, or should Mouth parts be limited by diet?",
          "Is a budget of 6 and a cap of 2 foreign parts the right starting point?",
          "Which Arena mode should be the default for friends: Presets, Normalized, or own builds?",
          "Should the old tiered Eyes, Wings, Jaws, Legs upgrades and mutations come back in any form, or be fully replaced by parts?",
        ]} />
      </Section>
    </Page>
  );
}


</cursor_untrusted_data_1337>```
