# Master Production & Technical Architecture Plan
**Project Working Title:** *Rossi Dynasty (1931 New York)* — Real-Time Crime Syndicate & City Simulation  
**Target Stack:** Unity 6.7 LTS (URP/HDRP) + Pure C# Simulation Core + Blender/KeenTools/CC4 Art Pipeline + Fab/Asset Store + 5-Agent GPT-6.3 Astra Workflow

---

## 1. Vision Synthesis & Reference Alignment

> [!IMPORTANT]
> **The game in one sentence:** *Gangsters: Organized Crime* played live, with the controls and the look of *Empire of Sin*.
> You give **jobs** to your crew (threaten, extort, bribe, raid, kidnap, bomb, kill). Jobs need nerve and equipment, guns are rare and illegal, and violence brings witnesses, police and revenge. Fighting is always real time. Section 4.0 describes the job system and has priority over every other system in this plan.

Based on your design brief and the reference materials in [New-Gangstr-Game](file:///C:/Users/idamj/Desktop/New-Gangstr-Game), this project blends **five distinct pillars** into one cohesive game:

1. **Jobs, Real-Time Fighting & Syndicate Economy** (*Gangsters: Organized Crime*): The player gives every crew member jobs, from threats to bombs. Fights happen live on the street. Every building has an owner, supply/demand inputs, staff, and neighborhood revenue. No turns — continuous time with speed controls (`Pause / 1x / 2x / 4x / 8x`).
2. **Controls, Look & Enterable Rackets** (*Empire of Sin*, but never its turn-based combat + [General-Gameplay](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/General-Gameplay-and%20design-Empire-of-Sin-Inspiration)): Smooth transition from city-wide district oversight down to individual streets and building interiors.
3. **Upgradable Family Compounds** (*The Godfather* + [Godfather refs](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/General-Gameplay-and%20design-Empire-of-Sin-Inspiration/Godfather)): Every family begins in a small, lightly guarded compound that can be entered, upgraded, defended, and relocated as power grows.
4. **Triple-A 1930s NYC Mood, Vehicle Physics & Trauma** (*Mafia: Definitive Edition*, *Mafia II/III*, *GTA IV* + [city_insp](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/city_insp)): Rain-slicked cobblestones, elevated trains, street trams, weighty 1930s vehicle suspension, witness-to-telephone-pole reporting, ambulance triage, physical ragdolls, and visceral gore.
5. **Target Look & UI Direction** ([ChatGpt-Ideas](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/Graphics-Guide/ChatGpt-Ideas)): Prohibition-era gold/obsidian HUD, top ledger bar (Clean Cash, Dirty Money, Respect, Turf, District Heat, Date/Speed), left crew roster with portraits and health bars, tactical RTS selection rings with combat stances (`Aggressive / Defensive / Hold Fire`), and a future third-person direct-control mode for the Capo.

> [!NOTE]
> **Clarification — AI Development Agents (`agents/`):**  
> Your [agents](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/agents) directory contains **5** subfolders (`Hrki`, `Ivan`, `Kiki`, `Kusman`, `Pavle`). These are intended as your **AI development agent team** (specialized ChatGPT/Astra agents with 3D avatars so you can watch them work), *not* in-game mobster characters. In-game mobsters/crew will use separate period-accurate 1930s character assets.

---

## 2. Engine Decision: Unity 6.7 LTS vs. Unreal Engine 5.7

Hardware verified on your development PC: **NVIDIA GeForce RTX 5070 Ti** + **AMD Ryzen 7 9800X3D (8-Core)**. Both engines will run comfortably on your machine; therefore, the decision rests on **shipping speed, simulation complexity, graphics workflow, and AI coding leverage (GPT-6.3 Astra)**.

### Recommendation: **Unity 6.7 LTS** (You Already Have It Installed)

> [!IMPORTANT]
> **Unity 6.7 LTS (Dec 2026) — URP vs. HDRP Choice:**  
> Since you already have **Unity 6.7 LTS**, stay on it (2-year LTS support window). In 6.7 LTS, **URP** gained **Surface Cache Global Illumination (SCGI)**, **updated SSR**, **GTAO**, **AGX tonemapping**, and **DLSS** alongside **Render Graph**—making it far closer to HDRP while having better **Asset Store** compatibility and active feature development. **HDRP** remains viable (mature volumetric fog, ray tracing, maintenance-stable). Benchmark a single rain-slicked street scene in both before locking your final pipeline.

| Evaluation Criteria | **Unity 6.7 LTS (HDRP)** *(Recommended)* | **Unreal Engine 5.7 (Lumen / Nanite)** |
| :--- | :--- | :--- |
| **Your Prior Experience** | **High advantage** — You already know Unity. | **Steep ramp** — Little prior Unreal experience + C++/UHT complexity. |
| **GPT-6.3 Astra Fit (Persistent Mode)** | **Best-in-class.** Pure C# `.cs` simulation assemblies, JSON data, and UI Toolkit `.uxml`/`.uss` can be edited, compiled, and unit-tested (`dotnet test`) autonomously without opening binary scenes. | **High friction.** Core gameplay relies heavily on binary `.uasset` files (Blueprints, AnimBPs, StateTrees, Material Graphs, Chaos Vehicle setups) that AI agents cannot reliably inspect or author without fragile workarounds. |
| **Deep Economy & AI Simulation** | **Ideal.** Decoupled pure `.NET` simulation ticks + Burst/Jobs handle thousands of goods, trucks, NPCs, and symmetric AI planners at `8x` speed cleanly. | Good via `MassEntity` + C++, but tightly coupled to Unreal's actor/tick lifecycle and slower C++ compile iterations. |
| **AAA 1930s Visuals** | **Achievable with setup.** HDRP + APV + GPU Resident Drawer + Volumetric Fog + Screen-Space GI / Ray-Traced Reflections (your RTX 5070 Ti handles this easily) + wet cobble Decals. Note: matches the exact Unity HDRP look in your concept sheets. | **Easier out-of-the-box.** Lumen handles 100+ seamless interiors dynamically with zero probe/bake tuning, and Nanite eliminates manual LOD creation. |
| **Characters, Ragdolls & Vehicles** | Requires targeted middleware (**Animancer + PuppetMaster**, **NWH Vehicle Physics 2**, **Magica Cloth 2**, **Blender/KeenTools/CC4**). | Built-in **MetaHuman**, **Chaos Vehicles**, **Physical Animation**, and **Niagara** out of the box. |
| **Blender Optimization Fit** | **Natural match.** You already plan to optimize models and LODs in Blender, pairing directly with GPU Resident Drawer. | Nanite reduces need for manual Blender LOD optimization. |

### When You Should Override This and Choose Unreal Engine 5.7
Choose **UE 5.7** *only if* photorealistic close-up faces (**MetaHuman**) and seamless zero-bake interior lighting (**Lumen**) are more important to you than rapid AI-assisted coding of the deep *Gangsters: Organized Crime* economy, and you are willing to invest 2–4 months mastering UE5 C++/Blueprints before shipping the simulation core.

### Recommended Unity 6.7 LTS Curated Package Stack
Keep third-party dependencies minimal, focused only on hard physics/animation problems:
* **Rendering:** HDRP + **Adaptive Probe Volumes (APV)** (disk-streamed per-pixel indirect lighting + day/night scenario blending; avoids LPPV conflicts) + **GPU Resident Drawer (GRD)** (`BatchRendererGroup` GPU culling/batching for dense brick blocks) + **DLSS / FSR**.
* **Animation:** **Animancer** (code-driven animation states instead of giant unreadable Animator graphs — vastly easier for GPT-6.3 Astra to maintain) + **Final IK**.
* **Ragdoll & Health Recovery:** **PuppetMaster** (RootMotion) — essential for active hit reactions, limping, collapsing into ragdoll when downed, and **physically recovering or loading onto an ambulance stretcher** without breaking skeletons.
* **Vehicle Physics:** **NWH Vehicle Physics 2** — configurable suspension travel, wet-road tire friction curves, body roll, detachable body panels/glass, and AI waypoint steering.
* **Cloth Simulation:** **Magica Cloth 2** — Jobs/Burst-accelerated long overcoats and dresses.
* **UI Framework:** **UI Toolkit (`UXML` + `USS`)** — web-like text markup for crisp Prohibition-era ledgers, tooltips, and scalable 4K HUDs (easily generated and iterated by GPT-6.3 Astra).

---

## 3. Core Architecture: Simulation-First & 3rd-Person Ready

Never couple economy, AI, or crime logic to Unity `MonoBehaviour` scripts. Structure the codebase into three strict assembly layers:

```mermaid
flowchart LR
    subgraph PureDotNet ["MafiaSim.Core (Pure .NET C# - Zero UnityEngine Refs)"]
        Clock["SimClock (Pause / 1x-8x)"]
        Econ["Economy & Goods Graph"]
        Heat["Crime, Heat & Raid System"]
        Trauma["Health, Trauma & Witness Dispatch"]
        AI["Symmetric Family Utility AI"]
    end

    subgraph Bridge ["MafiaSim.Bridge (Unity Sync & Pooling)"]
        Spawner["LOD & Actor Pooler"]
        TrafficMgr["Hybrid Traffic & Transit Mgr"]
        CommandBus["Player Order & Command Queue"]
    end

    subgraph View ["MafiaSim.Presentation (HDRP, Physics & UI)"]
        Cam["Dual Camera Rig (RTS -> 3rd Person)"]
        NWH["NWH Vehicles & Ragdolls"]
        VFX["HDRP Decals, Gore & Audio"]
        UIT["UI Toolkit Prohibition HUD"]
    end

    PureDotNet <--> Bridge
    Bridge <--> View
```

### Critical Rule for Future 3D Direct Control
Even though Phase 1 is strictly **top-down / isometric tactical control**, build the entire world at **true 1:1 metric scale** from Day 1:
* **1 Unity unit = 1 meter.** Characters = `1.80 m`; story height = `3.4 m`; sidewalks = `2.8 m`; two-lane cobblestone street + tram rails = `8.0 m` at least (Little Italy uses `10.8 m` so parked cars fit).
* **No miniature look.** Props keep their real size (an orange is 8 cm, a lamp bulb 6 cm). Close to the street the camera sits at eye level with a normal lens, and depth of field is used only in the sit-down scene.
* Every enterable building (Compounds, Fronts, Police Stations, Courts, Hospitals, Churches) uses a **Modular Shell + Ground-Floor Interior Prefab**. In top-down mode, a **Camera-Proximity Roof/Upper-Floor Cutaway** hides ceilings cleanly when you inspect inside; in the future 3rd-person phase, you simply swap the input/camera controller behind the Capo's shoulder without rebuilding a single street or doorway.

---

## 4. Deep Simulation Systems

### 4.0 Jobs & Equipment (The Core Loop)
**Loop:** pick a soldier → point at a target → choose a job → he walks there and does it live → fear, money, witnesses and heat follow.

| Tier | Job | What it does | Needs |
| :--- | :--- | :--- | :--- |
| **Basic** (low heat) | Threaten | Adds some fear, little risk | Nothing |
| | Beat up | More fear, the keeper may fight back | Nothing |
| | Smash the place | Closes the shop for a while | Nothing |
| | Extort | An afraid shop starts to pay protection | Enough fear |
| | Bribe | Buys silence. At the precinct the captain forgets a report | Money |
| | Bodyguard | Follows a friend and takes on any attacker | Nothing |
| **Serious** (medium heat) | Raid | Takes the cash at gunpoint | Gun |
| | Break knees | Great fear, the keeper is out for a while | Muscle |
| | Kidnap | Takes the keeper or a rival for ransom or questioning | Gun |
| | Ambush | Two or three men stop a rival delivery and take the load | Gun |
| | Rescue | Opens a rival cellar or the precinct cells and frees our people | Gun |
| **Extreme** (highest heat) | Kill | Removes a person for good | Gun |
| | Bomb | Destroys a business, the whole street panics | Bomb |
| | Torch | Burns the place down slowly | Petrol |
| | Torture | A captive gives up the safe and signs the shop over | Captive |
| **Supplies** | Buy gun, bomb, petrol | From the smuggler, small stock | Money |
| | Rob the armoury | Guns from the police precinct | Great nerve |

* **Guns are the most valuable thing in the city.** They are never sold legally. The smuggler refills slowly and every family wants the same few guns. Dead and arrested soldiers can lose theirs.
* **Skills decide the odds.** Muscle, charm and nerve of each soldier change the chance of every job. The job board shows the chance before the order is given.
* **Fear** belongs to one shop and one family. It fades with time, so protection needs visits. A rival can frighten a paying shop away from you.
* **Consequences:** every loud job can create a witness who runs to a telephone. Stopping the witness is a choice of its own.
* **Rivals use the same jobs, the same smuggler and the same odds.**
* **All numbers** live in `Data/Jobs`, `Data/Shops` and `Data/Underworld.asset`.
* **Aim:** a place, a person or a truck. Threaten, beat up, break knees, kidnap and kill work on named rivals, and the outcome is decided by a real fight instead of one roll. Only threats are decided by a roll.
* **Groups:** one gunman is enough for a raid, a kidnapping or an ambush. The others help with fists.
* **Revenge:** a family swears to get the soldier who hurt its people, and sends men after that soldier for a while.
* **Next jobs to add:** intimidate a juror (with the courthouse), collect from all shops on one round.

### 4.0b Territory map (Zoom-Out)
The wheel or `M` lifts the camera without a cut until the street becomes a map: family ground in colour, borders, names, share bar, soldiers, trucks and contested places. Every job can be given there by dragging a portrait or with a right click.

### 4.0c Orders, people and witnesses
* **Three clicks:** portrait, job, target, on the street and on the map. Possible targets show their odds, impossible ones their reason. Right click on anybody: Talk, Threaten, Attack or Leave alone.
* **Residents:** about 460 named people with a home, an age and a trade. Threats, beatings, kidnappings and murders happen to that person and stay.
* **Witnesses:** they remember until they are paid, frightened or dead. Open cases slow the decay of heat and make arrests more expensive. Later they testify at trials.
* **Job picker:** the jobs of a soldier are grouped as Legal, Non violent, Mild violent and Extreme (`JobSO.style`). A second click on the portrait or a click on empty ground puts the picker away.
* **Every building can be clicked:** the whole building gets a gold frame on the street and on the map, and a card shows owner, protection, fear, the people inside and the jobs there. 24 tenements around the district are playable addresses.
* **Next for people:** relatives who take revenge, jobs learned from gossip, witness protection.
* **Later: wall modes like The Sims.** Buildings stay whole for now. A setting will let the player choose whole walls, cut-away walls or foundations only (`Cutaway.HouseView`).

### Map layers
**Planned layers, not built yet.** The map will switch between layers, each with its own legend:

| Layer | Shows |
| :--- | :--- |
| Building value | What each address is worth and earns |
| Heat | Where the police look for us |
| Crime rate | Where jobs, shots and witnesses happened lately |
| Economy | Income, goods and supply routes |
| Fear and protection | Who pays whom and how afraid they are |
| Police presence | Patrols, bribed captains and dead telephones |

### 4.1 Real-Time Economy & Building Goods Graph
Every hand-placed building on the NYC map is backed by a `BuildingInstance` tied to a JSON-defined `BuildingArchetype`:

| Category | Examples | Inputs Required | Outputs & Mechanics |
| :--- | :--- | :--- | :--- |
| **Legal Businesses** | Grocery/Salumeria, Butcher, Bakery, Tailor, Hotel, Restaurant, Hardware, Auto Garage | Food Crates, Textiles, Parts, Coal/Fuel (delivered by Trucks) | Generates **Clean Cash**, low Heat; revenue scales inversely with local neighborhood crime/shootouts. |
| **Illegal Fronts & Rackets** | Speakeasy, Distillery, Gambling Den, Brothel, Loan Shark, Fence / Chop Shop | Booze Barrels, Luxury Contraband, Cash Float | Generates **Dirty Money** (higher margin) + **District Heat**; triggers Police Investigations/Raids and Rival Sabotage/Takeover attempts when unprotected or booming. |
| **Money Laundering** | Front-linked Restaurants, Laundromats, Nightclubs, Charities | Dirty Money + Clean Foot Traffic | Converts Dirty → Clean Cash at a configurable wash rate (`e.g. 75–88%`), capped by the legal front's plausible daily customer volume to prevent IRS/Police audit flags. |
| **Storage & Logistics** | Warehouses, Docks, Freight Yards | Bulk Shipments (Ships / Freight Trains) | Buffers goods against hijackings and feeds delivery truck orders across districts. |

### 4.2 Active Public Service & Civic Buildings
Each civic building contains interior workspaces, assigned NPC staff, and active dispatch queues:
* **Trucker Depots & Docks:** Spawn physical delivery trucks running real road-graph routes between Warehouses/Docks and Businesses. Trucks carry physical cargo manifests — rivals or your crew can **escort, tax, hijack, or bomb** shipments in transit.
* **Police Precincts:** Track per-district Heat, dispatch beat cops & patrol cars, process witness telephone reports, and stage **Swat/Raid Squads** once a front's `SuspicionMeter` crosses threshold. Cops and Captains have individual `Corruptibility` traits.
* **Lawyers & Courthouse:** Assigning your Consigliere/Fixer to a Law Firm unlocks **Bail Posting** (freeing arrested soldiers), **Injunctions** (delaying imminent front raids), **Witness Tampering**, and **Politician Bribes**.
* **Hospital & Morgue:** Dispatches ambulances with paramedics to trauma events, tracks bed occupancy/recovery timers for wounded mobsters, and logs permanent deaths.
* **Radio Station & Newspaper:** Dynamically reacts to major simulation milestones (gangland murders, raids, compound sieges, protection rackets). Propaganda/bribes at the Radio Station shift district public fear and Heat decay rates.
* **Church:** Boosts neighborhood goodwill (offsetting crime penalties), acts as a neutral diplomatic meeting ground between rival Dons, and provides modest charity-donation laundering.

### 4.3 Symmetric Rival Family AI
Every rival family operates under the **exact same rules, cash constraints, supply chains, and Heat penalties** as the player — zero hidden cheats.
* **Architecture:** Two-tier AI:
  1. **Strategic Family Planner** (ticks every ~15–30 sim seconds): Evaluates cash reserves, clean/dirty ratio, district Heat, undefended borders, and rival strength using a **Utility AI scorer** weighted by Family Personality (`Aggression`, `Greed`, `Caution`, `Vengeance`, `CorruptionAffinity`).
  2. **Operational Squad Dispatcher:** Converts strategic goals (`Extort Salumeria`, `Ambush Supply Truck`, `Bribe Precinct`, `Defend Compound`, `Hit Capo`) into actual crew orders using the exact same `OrderSystem` the player uses.
* **Archetypes:**
  * *Reckless / Violent:* Rapid armed takeovers, frequent drive-bys, high Heat generation, vulnerable to police crackdowns and supply starvation.
  * *Cautious / Merchant:* Focuses on legal fronts, laundering efficiency, lawyer retainers, and heavily fortified compounds; avoids open war unless provoked.
  * *Opportunist / Vulture:* Preys on neighborhoods destabilized by other families' gang wars and hijacks unescorted trucks.

### 4.4 Upgradable & Relocatable Compounds (*Godfather* Style)
* **Tier 1 (Starter Compound):** Small fenced alley lot or modest rowhouse/warehouse HQ, 2–3 guards, basic office + garage bay.
* **Tier 2 (Fortified Block / Estate):** Brick perimeter walls, manned gatehouse, vehicle pool, armory, infirmary room (speeds recovery without hospital police reports!).
* **Tier 3 (Grand Villa / Penthouse Estate):** Matching the [Rossi Compound](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/Graphics-Guide/ChatGpt-Ideas/c69fcc22-164d-4cd3-982d-a2a6412a9d22.png) reference — gated courtyard, fountain, multi-car garage, war room, vault, and elite guard patrols.
* **Relocation:** Families can purchase higher-tier compound plots in wealthier districts and transfer their HQ, vehicles, and stash via armed convoy.

---

## 5. Living NYC Map, Traffic & Transit Simulation

### 5.1 Hand-Crafted Modular NYC Districts (Zero Random Generation)
Instead of procedural city generation, build an authentic, hand-authored New York layout inspired by your [Godfather NYC map](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/General-Gameplay-and%20design-Empire-of-Sin-Inspiration/Godfather/godfather-game-nyc-world-map-2004-v0-bcotw9i5sxzg1.webp) and [city_insp](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/city_insp):
* **Districts:** *Little Italy* (dense brick tenements, salumerias, elevated rail), *The Docks & Harbor* (cargo cranes, warehouses, smuggling piers), *Downtown / Financial* (Art Deco skyscrapers, courts, banks, police HQ), *Industrial / Rail Yard* (distilleries, garages, trucker depots), and *Outskirts / Estates* (Tier 2–3 Compounds).
* **Modular Kit Efficiency:** Author ~15–20 reusable Blender modular facade pieces (ground-floor storefronts, upper brick bays, corner stones, fire escapes, water towers, awnings, streetlamps) that snap onto a 4m grid. Assemble unique handcrafted blocks quickly while **GPU Resident Drawer** batches draw calls efficiently.

### 5.2 Multi-Modal Hybrid Traffic Simulation
Simulating cars, trucks, trams, trains, and planes smoothly at `8x` speed requires a **3-tier fidelity LOD**:

1. **Tier 0 (Off-screen / Far):** Abstract kinematic progress along road/rail graph splines (`t` position on edge) — costs microseconds per frame.
2. **Tier 1 (Mid-distance Top-Down):** Pooled vehicle meshes smoothly interpolated on cubic Bezier lane splines with intersection traffic-light state machines.
3. **Tier 2 (Combat / Collision / Player Radius):** Instantly swaps into full **NWH Vehicle Physics 2** rigidbodies so explosions, PIT maneuvers, bullet punctures, and car crashes behave with weighty *GTA IV* / *Mafia* realism.

* **Street Trams:** Dedicated center-street rail splines with overhead catenary wires, automatic bell audio cues, and timed station stops where pedestrians board/alight.
* **Elevated & Freight Trains:** Inspired by your [9th Ave El photo](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/city_insp/04_AUTOCHROME_NEW_YORK-1200x833.jpg) — elevated steel viaduct splines cutting above streets (casting dramatic slatted shadows) + harbor freight trains delivering bulk shipments.
* **Airplanes / Seaplanes:** Scheduled high-altitude flight splines (propeller/seaplane silhouettes, audio pass-bys, harbor landings) adding sky life without blocking ground pathfinding.

---

## 6. Combat, Health Simulation, Emergency Dispatch & Gore

```mermaid
sequenceDiagram
    participant Shooter
    participant Victim
    participant Witness as Civilian Witness
    participant Pole as Telephone Pole / Callbox
    participant Precinct as Police Precinct
    participant Hospital as Hospital / Ambulance

    Shooter->>Victim: Ballistic Hit (Locational Damage)
    alt Non-Instant Fatal (Bleedout / Incapacitated)
        Victim->>Victim: Ragdoll Collapse (PuppetMaster) + Blood Pool Decal
        Victim->>Hospital: Trauma Alert (if discovered / reported)
    else Instant Fatal (Headshot / Explosion)
        Victim->>Victim: Ragdoll + Gore / Dismemberment
    end
    Witness->>Witness: Sight/Sound Cone -> Panic State
    Witness->>Pole: Sprint to Nearest Street Phone (Interceptable!)
    Pole->>Precinct: Crime Report + Suspect Description + Coord
    Precinct->>Precinct: Dispatch Patrol Cars / Detectives
    Hospital->>Victim: Ambulance Arrives -> Paramedic Triage Timer
    Note over Shooter,Hospital: Hitmen can finish downed targets before ambulance arrives,<br/>or intimidate/silence witnesses before they reach the telephone pole!
```

### Key Gameplay & Engineering Details
* **Always real time.** Fights are never turn-based and never move to a separate battle map. The player gives stances, cover and targets while the clock runs, or pauses to think.
* **Only armed soldiers shoot.** An unarmed soldier rushes in and uses fists, or runs when badly hurt. Losing a gun in a fight hurts more than losing money.
* **Men move in a fight.** They hide, lean out to shoot, change cover, flank, rush or stand in the open and fire. Stance, health and nerve decide which. Nobody stays behind one car until the end.
* **Health Simulation States:** Every character tracks `BloodVolume`, `Pain/Shock`, `OrganTrauma`, and `LimbIntegrity`. Downed characters enter `Incapacitated` (ragdolled, bleeding out over 30–90 real seconds). If paramedics reach them in time and stabilize them, **PuppetMaster** smoothly blends the body onto a stretcher / recovery pose.
* **Witness → Telephone Pole Mechanic:** Civilians who hear gunfire or see a corpse enter `Flee & Report` and pathfind to the nearest active street telephone pole or indoor phone. Stopping, bribing, or eliminating a witness mid-sprint keeps District Heat low and delays police arrival.
* **Gore & Trauma Visuals:**
  * **Blood Pools & Splatters:** Pooled **HDRP Decal Projectors** expanding dynamically beneath bleeding bodies, plus directional wall splatters on impact raycasts.
  * **Body Damage & Dismemberment:** Modular character limbs use split socket/cap meshes at elbow/knee/neck/waist joints; high-caliber shotguns, car bombs, or close-range Tommy guns swap the intact limb for a stump cap + physics-driven severed part + arterial spray VFX.

---

## 7. AI Dev Agent Team (`agents/`), 3D Avatars & Blender Asset Pipeline

### 7.1 Your 5 Named AI Development Agents from [agents](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/agents)
Assign each AI agent **strictly separated folder/assembly ownership** so parallel ChatGPT/Astra runs never overwrite each other's files or corrupt binary Unity scenes:

| Folder | Photo Notes (for 3D Avatar) | Suggested AI Agent Specialty | Owned Repo Scope |
| :--- | :--- | :--- | :--- |
| **[Hrki](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/agents/Hrki)** | Use `920537820` (front) & `920826219` (3/4); skip sunglasses (`784433140`). | **Lead Architect & Sim Engineer** | `MafiaSim.Core/` (economy, goods graph, heat, rival AI, clock) |
| **[Pavle](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/agents/Pavle)** | Use `35882095` & `517033044` (buzzcut) or `936495698` (mustache). | **Unity Gameplay & Physics Engineer** | `MafiaSim.Bridge/`, combat, vehicles, ragdolls, witness/EMS wiring |
| **[Kusman](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/agents/Kusman)** | Use `96012429` & `96129001` (daylight); avoid orange lighting (`853081475`). | **UI / UX & Game Balance Designer** | `Assets/UI/` (UXML/USS), `Data/` JSON catalogs & tuning |
| **[Ivan](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/agents/Ivan)** | Clean front portraits (`81768393`, `935700165`); add 1 side profile if desired. | **3D Tech Artist & Blender Pipeline** | `Tools/Blender/`, `AssetPostprocessor`, LODs, HDRP materials |
| **[Kiki](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/agents/Kiki)** | Use `903900870` & `123943787`; add 1 close-up front + side shot in even light. | **QA, Soak-Test & Integration Agent** *(optional 5th)* | `Tests/` (100-day headless sim tests, perf budgets, PR checks) |

### 7.2 3D Agent Avatar Visualizer (Keep It Lightweight)
* Use **Blender + KeenTools FaceBuilder** (and optionally **Character Creator 4**) to build the 4–5 stylized/realistic 3D avatars from the photos above.
* Drive them from a **simple JSON status feed** (`agent_status.json`: `state: idle | coding | testing | blocked`, `current_task`, `last_commit`) inside a **separate lightweight viewer scene** — do *not* tie your AI agent visualizer into the main game loop or let it delay Phase 1.

### 7.3 In-Game 3D Character & Hybrid Asset Policy
* **In-Game Characters (Separate from AI Agents):** Use period-accurate 1930s mobster/civilian/cop bases on the standard **Unity Humanoid Rig**, separate **Trench Coat Lower Skirt Mesh** driven by **Magica Cloth 2**, 3 strict LODs (`LOD0` 25k–35k tris, `LOD1` 10k, `LOD2` 3k), and pre-split limb sockets for runtime dismemberment.
* **Download / Purchase & Restyle:** Base 1930s vehicle packs (sedans, trucks, trams), generic civilian crowds, weapons (Thompson SMG, Colt 1911, Remington shotgun), street clutter (crates, barrels, hydrants, lampposts). Optimize all downloaded meshes in Blender (merge materials, bake trim sheets, enforce `1 unit = 1m`, generate clean colliders).
* **Custom Build in Blender:** Family Compounds (Tiers 1–3), Hero Landmarks (Precinct, Courthouse, Church, Radio Station, Docks), Modular NYC Brick Facade Kit, and the 4–5 AI Agent Avatars.

---

## 8. GPT-6.3 Astra Development Strategy

Because you plan to execute heavily with **GPT-6.3 Astra** (including Persistent Mode / Codex), design the repository around **machine-verifiable iteration loops**:

1. **Headless Simulation First (`dotnet test`):** Keep `MafiaSim.Core` completely independent of Unity. Astra can run 1,000+ lines of unit and multi-day soak tests (e.g., *"simulate 90 in-game days with 3 rival families and assert zero economy deadlocks or negative truck states"*) in milliseconds during long autonomous runs.
2. **Text-Only Scene Data & Catalogs:** Store all building types, goods recipes, weapons, vehicles, AI family personalities, and district layouts in **validated JSON schemas** + UI Toolkit `.uxml`/`.uss` files. **Never rely on Astra editing giant binary/YAML `.unity` scenes directly.** Instead, build deterministic `WorldLoader` scripts that instantiate the city from JSON + Prefab registries.
3. **Automated `AssetPostprocessor` Guardrails:** Have Astra write a Unity Editor `AssetPostprocessor` script in Phase 0 that automatically validates every Blender `.fbx`/`.glb` import (checks scale, enforces mipmaps/compression, flags >3 material slots, generates default LODGroup distances).
4. **In-Game Debug & Telemetry Overlay:** Build a headless simulation logger + console overlay (just like the console shown in [ChatGpt-Ideas/76d75ad3](file:///C:/Users/idamj/Desktop/New-Gangstr-Game/Graphics-Guide/ChatGpt-Ideas/76d75ad3-0bcf-446c-a7cc-d80e64b548ec.png)) so both you and Astra can inspect why an AI family attacked, why a truck stalled, or why heat spiked.

---

## 9. Phased Execution Roadmap

### Phase 0: Foundation & Tooling Setup (Weeks 1–2)
* Install **Unity 6.7 LTS** (HDRP template, APV & GPU Resident Drawer enabled) + Git LFS + Blender pipeline rules.
* Create pure C# `MafiaSim.Core` + NUnit test suite + JSON data schemas.
* Write Unity `AssetPostprocessor` and a graybox 4x4 Little Italy block with true 1:1 human scale and a Dual-Mode Camera stub (RTS top-down active, 3rd-person slot reserved).

### Phase 1: The Playable Vertical Slice — Jobs, Economy & Orders (Weeks 3–7)
* Implement the **job board** for every crew member (section 4.0), small shops that can be extorted, and scarce illegal guns, bombs and petrol.
* Hand-craft 1 detailed Little Italy block + 1 Tier-1 Starter Compound (with roof-cutaway enterable interior).
* Implement core simulation loop: 1 Grocery (Legal), 1 Speakeasy (Illegal Front), 1 Distillery, 1 Warehouse/Trucker Depot, 1 Police Station, 1 Hospital.
* Implement physical supply trucks, clean vs. dirty money laundering, basic Heat, and RTS crew order issuance (`Move`, `Guard`, `Collect`, `Operate Front`).
* Build Prohibition-era UI Toolkit HUD (Top Bar, Crew Panel, Building Inspector, 1x–8x time controls).

### Phase 2: Combat, Witness/EMS & Gore (Weeks 8–13)
* Build in-game 1930s character assets (separate from your AI dev agent 3D avatars) on a shared Unity Humanoid rig.
* Integrate **Animancer + PuppetMaster** for realistic gunplay, cover, hit reactions, and ragdoll collapse.
* Implement **Witness → Telephone Pole → Police Dispatch** + **Ambulance Rescue / Bleedout** loop.
* Implement HDRP blood decals, arterial spray, and modular limb dismemberment.

### Phase 3: Rival AI, Compounds & Civic Depth (Weeks 14–19)
* Rivals compete for shops and guns with the same jobs, including ambushes, rescues, revenge and hits on named people.
* Add the map layers from section 4.0b once heat, value and income differ by street.
* Activate **2–3 Symmetric Rival Families** with distinct Utility AI personalities (*Reckless*, *Merchant*, *Opportunist*).
* Implement Compound Tiers 1–3, defensive upgrades, relocation convoys, and compound siege gameplay.
* Bring **Lawyers/Courthouse**, **Radio Station/Newspaper**, and **Church** online with full systemic hooks.

### Phase 4: Living NYC Expansion & Multi-Modal Transit (Weeks 20–26)
* Expand the hand-crafted NYC map across all 5 districts (*Little Italy*, *Docks*, *Downtown*, *Industrial*, *Estates*).
* Integrate **NWH Vehicle Physics 2** for 1930s cars/trucks + **Street Trams**, **Elevated/Freight Trains**, and **Ambient Airplanes**.
* Polish HDRP lighting scenarios (Morning, Sunset, Rainy Night with volumetric fog and wet cobbles), sound design, and Prohibition ledger screens.

### Phase 5: Third-Person Capo Direct Control (Post-Core Milestone)
* Enable seamless toggle (`Tab` / button) from Top-Down RTS Command into over-the-shoulder 3rd-person control of the Capo.
* Add third-person cover shooting, manual vehicle driving, and close-up interior walk-throughs — powered by the exact same 1:1 world, AI, traffic, and simulation core built in Phases 1–4.
