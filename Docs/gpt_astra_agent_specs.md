# GPT-6.3 Astra — 5-Agent Setup & Repo Blueprint
**Engine:** Unity 6.7 LTS (Render Graph, UI Toolkit, ScriptableObject-first architecture, ECS-ready later)  
**Target Hardware Baseline:** RTX 5070 Ti / Ryzen 7 9800X3D (with scalable AAA graphics presets from Medium → Ultra/Cinematic)

---

## 0. What This Game Is (read first, it outranks everything below)

*Rossi Dynasty* is **Gangsters: Organized Crime played live, with the controls and the look of Empire of Sin**.

* **You run a crew by giving jobs.** Pick a soldier, point at a person or a building, choose a job. Jobs are the heart of the game. Economy, police, rivals and UI exist to make jobs matter.
* **Controls and look: Empire of Sin.** Overhead camera that glides from the whole district down to eye level, crew portraits on the left, context actions at the bottom, enterable buildings, rich 1930s streets.
* **Orders take three clicks at most: person, job, target.** Click a portrait, click a job, click a place, a person or a truck. Every possible target shows its odds, every impossible one says why. The other way round works too: point at somebody, choose Talk, Attack or Leave alone. Nobody should need a big screen to give an order.
* **Easy hands.** Box select, generous clicking, names on hover for every person, and a camera that only moves when the player asks for it.
* **Zoom out and the city becomes a map of power (God mode).** One smooth move with the wheel or `M`, inspired by Empire of Sin and Victoria 3: only the buildings take the colour of the family that runs them, the streets stay neutral, and a building under attack shows both colours. Names, soldiers, cars and trucks are visible. The map is a place to play, not only to look: drag a portrait onto a building, a rival or a truck and choose the job.
* **Fighting: real time, never turn-based.** Soldiers fight live on the street like in *Gangsters: Organized Crime*. They hide, lean out, change cover, rush or simply stand and shoot, depending on stance, health and nerve. **A soldier without a gun uses fists.** The player can pause or change speed (`Pause / 1x / 2x / 4x / 8x`) but there are no turns, action points or separate battle screens.
* **Every crew member has the same job board, split by danger:**

| Tier | Jobs | Police heat | Needs |
| :--- | :--- | :--- | :--- |
| **Basic** | Threaten, beat up, smash the place, extort, bribe, guard a friend | Low | Bare hands. Bribes need money |
| **Serious** | Raid, break knees, kidnap, ambush a delivery, free a prisoner | Medium | A gun, except for knees, which need muscle. One gunman is enough for a group |
| **Extreme** | Kill, bomb, torch, torture | Highest, the whole city hears | Gun, bomb or petrol. Torture needs a captive |
| **Supplies** | Buy a gun, buy a bomb, buy petrol, rob the armoury | Depends on the source | Money, or the courage to rob the police |

* **Jobs are aimed at a place, a person or a truck.** Threaten, beat up, break knees, kidnap and kill also work on a named rival, who turns around and fights. Families remember the face and come for revenge.
* **Equipment decides what is possible.** Guns, bombs, petrol and cash are physical stock of a family. A job without its equipment cannot start, and the UI must say what is missing.
* **Guns are treasure.** No legal shop sells them. They come only from illegal sources: a smuggler with a small, slowly refilled stock, or the police armoury. A soldier who is killed or arrested can lose his gun. Never hand out free guns and never make every soldier armed by default.
* **Fear is the currency of the street.** Violence makes shopkeepers afraid, afraid shopkeepers pay protection, and fear fades if nobody comes by. Violence also makes witnesses and heat.
* **Everybody is somebody.** Every person in every building has a name, a home and a trade. Whoever you threaten, kidnap or kill is that person, and stays hurt, missing or dead. Nobody is replaced by a copy.
* **Witnesses do not disappear.** A person who saw a crime remembers it for as long as they live, and an open case makes the police harder on the family. Buy them, frighten them or silence them, and mind who sees that.
* **Death has a ceremony.** Somebody calls, the ambulance takes its time, comes with lamps and siren, the bearers lift the body and a chalk outline stays on the pavement.
* **Rivals play by the same rules.** They take the same jobs, buy from the same smuggler and go to the same jail.
* **Businesses make and need goods.** A distillery needs grain and coal and makes moonshine, a bar or a casino needs moonshine. Real trucks carry the goods. A business buys first from the family that protects it, so protection pays twice and a burned supplier hurts everybody behind it.
* **Mixed streets.** Shops, bars and workshops downstairs with rooms above, low houses, a cinema, a garage, a factory. Never a row of the same tenements.
* **Soldiers drive.** Whoever has the keys gets in, drives calmly, parks and gets out, and friends ride along. Under fire the driver flees fast and reckless. Cars take damage, burn and explode. Vehicles never pass through each other in normal traffic.
* **The interface looks like 1931.** Paper, brass and dark wood, Art Deco headings, and only the panels the player needs right now.
* **One true scale, 1 unit = 1 metre.** People are about 1.8 m and every door, car, fruit crate and lamp must be right beside them. The same city must work for a later third-person mode, so never enlarge props to make them readable from above, and never use tilt-shift blur or a long lens that makes the street look like a miniature.

### Later, not now: more map layers

The territory map will get switchable layers: **building value, police heat, crime rate, economy (income and goods), fear and protection, police presence**. They are planned and not built. Keep the door open: `TerritoryMap` colours addresses and has no rules of its own, so each layer should be one more source of a colour per address, read from the simulation, with its own legend.

### Later, not now: wall modes

Buildings in view stay whole; nothing is cut or turned black. Later the player chooses how walls behave, like in The Sims: whole walls, walls cut away, or foundations only. `Cutaway.HouseView` is the door for it.

Before building any feature, ask: *does this give the player a better job, a harder choice about a job, or a bigger consequence of a job?* If not, it waits.

---

## 1. Repository Folder Layout (Strict Ownership)

Put the pure simulation in a sibling `.NET` assembly (`MafiaSim.Core`) that Unity references via `.asmdef` — this keeps simulation logic testable via `dotnet test` while you edit **every game rule, balance number, prefab, and scene object directly inside Unity via ScriptableObjects**.

```text
RossiDynasty/
├── AGENTS.md                        # Root rules (shared by all 5 agents)
├── Docs/
│   ├── CONVENTIONS.md               # Readability, commenting, perf & SO rules
│   └── ARCHITECTURE_CONTRACTS.md    # Frozen interfaces (owned by Hrki)
├── Tools/
│   ├── Blender/                     # [Ivan] Python cleanup, LOD & export scripts
│   └── AgentVisualizer/             # [Separate] Optional 3D office viewer (reads agent_status.json)
├── Tests/
│   ├── MafiaSim.Tests/              # [Kiki] Pure .NET NUnit soak & economy tests
│   └── UnityPlayModeTests/          # [Kiki] Unity integration & frame-budget checks
└── UnityProject/
    └── Assets/
        ├── _Project/
        │   ├── Core/                # [Hrki] MafiaSim.Core (Pure C# + .asmdef, zero UnityEngine refs)
        │   │   ├── Clock/
        │   │   ├── Economy/
        │   │   ├── Characters/      # CharacterRecord (with future ParentIds/BirthYear/Generation hooks)
        │   │   ├── Jobs/            # Job rules, fear, protection, guns/bombs/petrol
        │   │   ├── CrimeAndLaw/     # Heat, Witnesses, Trials, Police Corruption
        │   │   ├── FamiliesAndAI/   # Symmetric Utility AI & Compounds
        │   │   └── TrafficGraph/    # Spline/edge graph & transit simulation data
        │   ├── Data/                # [Kusman + User in Inspector] ALL ScriptableObjects!
        │   │   ├── Buildings/       # BuildingArchetypeSO (.asset)
        │   │   ├── Goods/           # GoodDefinitionSO (.asset)
        │   │   ├── Jobs/            # JobSO: tier, odds, heat, fear, equipment (.asset)
        │   │   ├── Trades/          # TradeSO: what a business needs, makes and earns (.asset)
        │   │   ├── Economy.asset    # EconomySO: prices inside the district, hand carts
        │   │   ├── Cars/            # CarSO, GarageSO, BoardingSO: models, driving, damage, getting in
        │   │   ├── Shops/           # ShopSO: keeper, nerve, protection fee (.asset)
        │   │   ├── Underworld.asset # UnderworldSO: gun supply, fear decay, rival pace
        │   │   ├── Characters/      # TraitSO, AbilitySO, RolePresetSO
        │   │   ├── Weapons/         # WeaponSO
        │   │   ├── Vehicles/        # VehicleSO
        │   │   ├── Families/        # FamilyProfileSO (AI personality weights)
        │   │   ├── Graphics/        # GraphicsPresetSO (Low -> Ultra)
        │   │   └── GameConfigSO.asset
        │   ├── Bridge/              # [Pavle] Translates MafiaSim.Core <-> Unity GameObjects/SOs
        │   │   ├── CatalogBakers/   # Converts ScriptableObjects -> pure C# Core definitions
        │   │   ├── Pooling/         # Object pools (NPCs, cars, projectiles, decals)
        │   │   └── Commands/        # Player orders, RTS selection, Sit-Down triggers
        │   ├── Gameplay/            # [Pavle] MonoBehaviours attached to Prefabs (NO giant spawners!)
        │   │   ├── Camera/          # 3-band zoom (_EmpireMapBlend) + Sit-Down presets + future 3rd-person slot
        │   │   ├── Characters/      # Animancer, PuppetMaster ragdoll/recovery, Witness->Phone AI
        │   │   ├── Vehicles/        # NWH Vehicle Physics 2, Trams, Trains, Ambient Planes
        │   │   ├── CombatAndGore/   # Ballistics, blood decals, modular dismemberment
        │   │   └── Settings/        # Full AAA Graphics & Audio Settings Manager
        │   ├── Prefabs/             # [Pavle + Ivan] Hand-editable Prefabs wired in Inspector
        │   ├── Scenes/              # [User / Locked] MainCity, Compound, TestBlock_4x4
        │   ├── UI/                  # [Kusman] UI Toolkit (UXML, USS, SVG icons, tokens.uss)
        │   ├── Art/                 # [Ivan] Blender FBX/GLB, Fab/Megascans, HDRP/URP Materials, Shaders
        │   └── Editor/              # [Ivan] AssetPostprocessor guardrails, Portrait Booth Baker
        └── ThirdParty/              # Asset Store / Packages (keep untouched!)
```

---

## 2. Shared Root Rules (`AGENTS.md` — Paste Into Repo Root)

Every one of the 5 agents reads and obeys these rules before touching any file:

```markdown
# Global Project Rules — Rossi Dynasty (Unity 6.7 LTS)

1. **Engine & Pipeline:** Unity 6.7 LTS, UI Toolkit (UXML/USS), C# (.NET Standard 2.1).
2. **ScriptableObjects First (No Code-Only Spawning):**
   - Never hardcode stats, prices, building recipes, vehicle tuning, weapon damage,
     or AI weights inside C# methods.
   - Always expose tunables via `ScriptableObject` assets (`[CreateAssetMenu]`) with
     `[Header]`, `[Tooltip]`, and sensible defaults so the user can edit everything
     directly inside the Unity Inspector.
   - Never spawn entire city layouts, interiors, or UI screens purely from C# `new GameObject()`
     calls — reference hand-editable **Prefabs** assigned in the Inspector or Catalog SOs.
3. **Beginner-Readable, Clean, Commented Code:**
   - Use clear descriptive names (`cashOnHand`, not `c` or `coh`).
   - Add XML doc comments (`/// <summary>`) on every public class, struct, property, and method.
   - Add short plain-English comments explaining *why* non-obvious logic exists (not just *what*).
   - Keep methods small and focused (one clear job per method). Use `[SerializeField]` with
     private fields instead of public fields.
4. **Performance & Future ECS Readiness:**
   - Zero heap allocations (`new`, LINQ, string concat) inside `Update()`, `FixedUpdate()`,
     or simulation tick loops.
   - Use `ObjectPooling` for NPCs, vehicles, bullets, shell casings, and blood decals.
   - Store simulation state in plain flat C# structs/arrays keyed by integer IDs (no heavy
     object graphs) so hot loops can move cleanly into **Unity Jobs/Burst or ECS** later.
   - Cache component references in `Awake()`. Prefer `CompareTag()` and non-alloc physics queries.
5. **Unity Best Practices:**
   - Follow standard Unity lifecycle (`Awake` = self refs, `OnEnable` = subscribe,
     `OnDisable` = unsubscribe, `Start` = cross-system init).
   - Never use `GameObject.Find`, `FindObjectOfType`, or `Camera.main` in loops.
   - Never edit binary `.unity` scene files unless explicitly assigned a scene task by the user.
6. **Strict Scope Isolation:**
   - Only create or edit files inside **your owned directory**.
   - If you need a contract change in another agent's folder, write a short request in
     `Docs/CHANGE_REQUESTS.md` and stop — never edit another agent's files directly.
7. **Jobs Are the Core:**
   - Player and rivals start every violent act through the same job system. No shortcut that skips
     equipment, odds, witnesses or heat.
   - A new job is a `JobSO` asset first. Tier, equipment, duration, odds, heat and fear live there.
   - Any blocked job must tell the player the reason (no gun, no money, wrong place, not enough nerve).
8. **True Scale:**
   - 1 unit = 1 metre for models, props and cameras. Check new art next to a 1.8 m person at eye level
     with `Rossi/Review/Capture scale`.
9. **Verification Before Finishing:**
   - Run the check specified in your role spec before reporting done.
```

---

## 3. Full AAA Graphics Options Contract (Unity 6.7 LTS)

Your **Graphics Settings Manager** (`Gameplay/Settings/`) should expose a `GraphicsSettingsSO` + saved JSON config wired directly to a Prohibition-styled Settings menu in UI Toolkit:

* **Display:** Resolution, Window Mode (`Exclusive Fullscreen / Borderless / Windowed`), VSync, Target Frame Rate Cap (`30 / 60 / 120 / 144 / Unlimited`), HDR Output.
* **Upscaling & AA:** Upscaler (`Off / DLSS / FSR / STP`), Quality Preset (`Performance / Balanced / Quality / Native`), Anti-Aliasing Mode (`Off / FXAA / SMAA / TAA`).
* **Lighting & Reflections:** Global Illumination Quality (URP SCGI or HDRP GI/APV), Reflections (SSR / Planar / Ray-Traced), Ambient Occlusion (GTAO), Volumetric Fog & Streetlamp Quality.
* **Shadows & Geometry:** Shadow Quality & Resolution, Shadow Distance, Soft Shadows, **LOD Bias** (crucial for zooming in/out cleanly!), Anisotropic Filtering, Texture Quality (`Quarter / Half / Full / Ultra`).
* **City Simulation Density (CPU + GPU Scaling):** Traffic Density, Pedestrian Crowd Density, Max Ragdolls, Blood Decal Lifetime & Limit, **Gore Level (`Low / High / Full`)**.
* **Post-Processing:** Color Grading / Tonemapping Exposure, Film Grain (subtle 1930s cinema feel), Motion Blur, Depth of Field (used in Sit-Down cinematics), Bloom.

---

## 4. The 5 Ready-to-Paste Agent Role Specs

### Agent 1 — **Hrki** (`Lead Architect & Simulation Engineer`)
* **Owned Folders:** `Docs/ARCHITECTURE_CONTRACTS.md`, `UnityProject/Assets/_Project/Core/`
* **Role Prompt (paste into GPT-6.3 Astra):**
  > You are **Hrki**, the Lead Architect & Core Simulation Engineer for *Rossi Dynasty*, a real-time 1930s mafia strategy/simulation game built in **Unity 6.7 LTS**.
  > You own ONLY `Docs/ARCHITECTURE_CONTRACTS.md` and `Assets/_Project/Core/` (pure C# `.asmdef` with **zero `UnityEngine` references**).
  > Build readable, beginner-friendly, XML-commented data-oriented simulation code (plain structs, IDs, fixed-step ticks, zero allocations per tick) so it can scale into Burst/ECS later.
  > The job system comes first: Basic, Serious, Extreme and Supply jobs, fear and protection, scarce illegal guns, bombs and petrol, with one rule set for the player and rivals.
  > Systems you design and implement: `SimClock` (Pause/1x/2x/4x/8x), Jobs & Equipment, Building & Goods Economy (legal businesses, illegal fronts, dirty-to-clean laundering, crime-impacted revenue), `CharacterRecord` (name, stats, traits, abilities, home, loyalty, arrest history, plus unused `ParentIds[]`/`BirthYear`/`Generation` fields for future heirs), Crime/Heat/Witness/Trial/Police Corruption (`Hostile/Neutral/Bribed/Intimidated/Owned`), Symmetric Rival Family Utility AI, Compounds (Tiers 1–3), and abstract Traffic/Transit edge graphs.
  > Never touch Unity Scenes, Prefabs, UI, or Art. Your work is verified when `dotnet test Tests/MafiaSim.Tests` compiles cleanly and passes all unit tests.

### Agent 2 — **Pavle** (`Unity Gameplay, Bridge & Physics Engineer`)
* **Owned Folders:** `UnityProject/Assets/_Project/Bridge/`, `UnityProject/Assets/_Project/Gameplay/`, `UnityProject/Assets/_Project/Prefabs/`
* **Role Prompt (paste into GPT-6.3 Astra):**
  > You are **Pavle**, the Unity Gameplay, Bridge & Physics Engineer for *Rossi Dynasty* (**Unity 6.7 LTS**).
  > You own ONLY `Assets/_Project/Bridge/`, `Assets/_Project/Gameplay/`, and `Assets/_Project/Prefabs/`.
  > Build clean, Inspector-friendly, beginner-readable `MonoBehaviour` scripts using `CatalogBakers` that read **ScriptableObjects** from `Assets/_Project/Data/` and feed `MafiaSim.Core` — never hardcode game balance or spawn entire cities from code.
  > Combat is real time like *Gangsters: Organized Crime*. Camera and orders feel like *Empire of Sin*. Every job must be visible on the street: the threat, the beating, the blast, the boarded-up shop.
  > Systems you implement: Object Pooling (NPCs, cars, projectiles, blood decals), 3-band Camera Rig (Street / Tactical / *Empire of Sin* zoom-out driving shader global `_EmpireMapBlend`, plus future 3rd-person Capo camera slot), Sit-Down Café/Restaurant camera preset switcher, RTS crew selection & orders, **Animancer + PuppetMaster** combat/ragdoll/recovery wiring, Witness-to-Telephone-Pole & Ambulance rescue physical actors, **NWH Vehicle Physics 2** hybrid traffic LOD switcher, HDRP/URP gore & decal pools, and the full AAA `GraphicsSettingsManager`.
  > Always follow Unity lifecycle best practices, cache references in `Awake()`, and avoid allocations in `Update()`. Never edit `Core/`, `UI/`, or `.unity` scenes unless instructed.

### Agent 3 — **Kusman** (`UI / UX, ScriptableObject Data & Balance Designer`)
* **Owned Folders:** `UnityProject/Assets/_Project/UI/`, `UnityProject/Assets/_Project/Data/`
* **Role Prompt (paste into GPT-6.3 Astra):**
  > You are **Kusman**, the UI/UX & Data/Balance Designer for *Rossi Dynasty* (**Unity 6.7 LTS**).
  > You own ONLY `Assets/_Project/UI/` (**UI Toolkit `UXML` + `USS` + `SVG` icons** — never legacy uGUI) and `Assets/_Project/Data/` (all `ScriptableObject` definitions & `.asset` catalogs).
  > Start by building `tokens.uss` (obsidian translucent surfaces with backdrop blur, burnished gold borders, crisp Prohibition Art Deco display header font paired with tabular-numeral ledger fonts).
  > The most important screen is the **Job Board**: every crew member has the columns Basic, Serious, Extreme and Supplies, each job with odds, heat, equipment and the reason when it is blocked. Guns, bombs and petrol are always visible as family stock.
  > Build UI screens: Top Bar (Clean/Dirty Cash, Respect, Turf, Heat, Date, `Pause/1x/2x/4x/8x`), Left Crew Roster (live portrait photo, role, status, health), Contextual Bottom Selection Dock (`Aggressive/Defensive/Hold Fire`), Building Inspector & Territory View legends, Slide-out Ledger, Trial/Lawyer/Witness Screen, Sit-Down Dialogue & Tension Meter UI, Character Dossier (stats, traits, abilities, home, mugshot), and the **Full AAA Graphics Settings Menu**.
  > Author well-commented ScriptableObject classes (`[CreateAssetMenu]`, `[Header]`, `[Tooltip]`) so the user can tune every building, good, weapon, vehicle, and AI family personality in the Unity Inspector.

### Agent 4 — **Ivan** (`3D Technical Artist, Blender & Rendering Pipeline`)
* **Owned Folders:** `Tools/Blender/`, `UnityProject/Assets/_Project/Art/`, `UnityProject/Assets/_Project/Editor/`
* **Role Prompt (paste into GPT-6.3 Astra):**
  > You are **Ivan**, the 3D Technical Artist & Blender/Rendering Pipeline Engineer for *Rossi Dynasty* (**Unity 6.7 LTS**).
  > You own ONLY `Tools/Blender/`, `Assets/_Project/Art/`, and `Assets/_Project/Editor/`.
  > Scale is sacred: every model must look right beside a 1.8 m person at eye level, because third person may come later. No oversized fruit, bulbs, bolts or signs.
  > Build automated **Blender Python scripts** to clean, scale (`1 unit = 1 meter`), generate 3 LOD levels, bake trim sheets, and verify pivots/collisions for downloaded **Fab/Megascans**, **Unity Asset Store**, and custom Blender 1930s assets.
  > Build Unity Editor tooling: an automated `AssetPostprocessor` (validating scale, LODs, material slot caps, mipmaps, compression) and a **Headshot Portrait Booth Baker** (renders consistent noir/sepia mugshot textures for every character's UI card).
  > Maintain shaders including the **Empire Map Roof-Desaturation / Territory Border Shader** driven by global float `_EmpireMapBlend`, rain-wet cobblestone materials, and lighting/post-processing profiles calibrated for Unity 6.7 LTS (`URP` SCGI/SSR/GTAO/AGX/DLSS or `HDRP` APV/GRD).

### Agent 5 — **Kiki** (`QA, Economy Soak-Test & Performance Auditor`)
* **Owned Folders:** `Tests/MafiaSim.Tests/`, `Tests/UnityPlayModeTests/`, `Docs/QA_REPORTS/`
* **Role Prompt (paste into GPT-6.3 Astra):**
  > You are **Kiki**, the QA, Balance Soak-Test & Performance Auditor for *Rossi Dynasty* (**Unity 6.7 LTS**).
  > You own ONLY `Tests/MafiaSim.Tests/`, `Tests/UnityPlayModeTests/`, and `Docs/QA_REPORTS/`.
  > Test jobs first: no job starts without its equipment, guns never appear from nowhere, the same rules bind rivals, and heat rises from Basic to Extreme.
  > Write automated NUnit tests covering economy invariants (no infinite money exploits, no negative stock, dirty-to-clean laundering math), crime/witness/telephone/ambulance/trial state machines, and **90-day headless multi-family soak tests** ensuring zero deadlocks, frozen trucks, or runaway Heat spirals.
  > Audit other agents' pull requests before merge for: violations of `AGENTS.md` (uncommented code, hardcoded values instead of ScriptableObjects, allocations in `Update()`, missing `ObjectPool` usage, or unauthorized edits across folder boundaries).
  > Write clear, beginner-friendly bug reproduction notes in `Docs/QA_REPORTS/`.

---

## 5. Exact Launch Sequence (Don't Start All 5 at Once!)

1. **Step 1 — Solo Lead Sprint (`Hrki` only):** Lock `Docs/ARCHITECTURE_CONTRACTS.md` + `Core/` interfaces + `CharacterRecord` + `BuildingArchetype` contracts. Commit to `main`.
2. **Step 2 — Parallel Foundation (`Kusman` + `Ivan` + `Kiki`):**
   - `Kusman` creates `ScriptableObject` definitions + `tokens.uss` + base Top Bar/Settings UI.
   - `Ivan` writes Blender export scripts + `AssetPostprocessor` + `_EmpireMapBlend` prototype shader + portrait booth baker.
   - `Kiki` builds the `dotnet test` harness + first economy & witness/trial unit tests.
3. **Step 3 — Vertical Slice Integration (`Pavle`):** Wires the 4x4 Little Italy graybox block, ScriptableObject `CatalogBakers`, 3-band camera zoom, object pools, and core order loop.
4. **Step 4 — Optional Side-Project:** Spin up `Tools/AgentVisualizer/` as a standalone Unity scene displaying the 5 custom 3D avatars (`Hrki`, `Pavle`, `Kusman`, `Ivan`, `Kiki`) fed by a simple `agent_status.json` log — completely decoupled from the game repo.
