# Rossi Dynasty | Little Italy, June 1931

The player manages the Rossi family from an overhead real-time view. The camera can inspect the street, buildings and district. Direct control of the Capo is reserved for a later milestone in the same world. The separate Breakwater prototype has no authority over the simulation.

## One simulation
- MafiaSim.Core has no engine references. The bridge translates the authoring catalog to definitions at startup and feeds elapsed seconds to SimClock. No component independently progresses an order, delivery, arrest or business.
- All arrays use stable zero-based IDs. A negative ID means absent. Money is in whole dollars, goods are in indivisible crates or barrels, distances are in metres, health and police attention are percentages. Time advances in fixed steps, including at 2x, 4x and 8x. At pause, the camera and interface still work.
- Building IDs join authored entrances, businesses and stocks. Moving between sites uses the street graph. A crew member is assigned to one order and one destination. Reassigning a worker ends that worker's previous task. Guard, collect and operate require arrival.
- Supply trucks reserve stock at departure, carry a manifest and deliver once on arrival. Retail businesses require deliveries. Legal revenue falls with crime. Illegal revenue increases police attention. Only a staffed legal front with sales can wash dirty money. The wash consumes dirty money and never creates more clean money than it consumed.
- Commands are the only way to change orders. A rival family must use the same commands, stocks, prices and police constraints. UI reads simulation state. Scene transforms interpolate progress and never create income.
- The first district is one block. The executive decision is how to divide a small crew between production, cash collection and protection while meeting a deadline. Expansion, civic services and direct control must build on these contracts.

The design sources are mafia_game_master_plan.md and gpt_astra_agent_specs.md in the user's New-Gangstr-Game reference folder.

## Street services
- `DistrictSimulation.EnableEmergency` is optional and runs after `EnableWar`. Scenarios without it keep the older hospital and police timers. All families follow the same rules.
- Each site has at most one `Witness` in action: Free, Running, Calling, then Silenced or Reported. With residents enabled the witness is a real person nearby. The first shot starts the run to the nearest telephone outside `PhoneSafety`. `Intercept` sends a soldier after the witness. Hush money is paid in clean dollars. Threats cost police attention instead.
- A completed call adds police attention to the attacker and half of it to the owner, then dispatches the one patrol car. Officers end the fight and book one attacker. A bribed captain ends the fight without an arrest.
- A soldier at zero health stays on the street as Bleeding. `BleedOut` holds the tick of death.
- Every body on the ground, soldier or resident, has a `Casualty`: somebody calls after a delay, the ambulance drives, waits until the shooting has stopped, and the bearers walk, lift and stow. `Medics.cs` decides these ticks. Unity only acts them out and never decides when a body is gone.
- All vehicles with an identity drive on the grid in `Streets.cs` and `Driving.cs` and stay in their lane. A delivery is a loop round the block, so a truck never turns round in the street.
- Death never changes the length of the crew arrays. A recruit takes over the same crew ID with a new name, so every array keyed by crew ID stays valid.
- `UpgradeCompound` uses one-based tiers in `FamilyLedger` and zero-based `EmergencyRules.Tiers`. Higher tiers shorten hospital time and add police attention decay.

## Jobs and equipment
- `DistrictSimulation.EnableJobs` is optional and runs after `EnableEmergency`. Scenarios without it behave as before, and every soldier there counts as armed.
- A `Mark` is an address where a job can happen. Marks list the sites first, in building order, then the small shops. Arrays indexed by mark, such as `Witnesses`, cover both.
- `JobKind` values are stable: they index `JobRules.Jobs` and match the order of `Data/Jobs`. Add new kinds at the end.
- `StartJob`, `StartJobOn` (a person) and `StartAmbush` (a truck) are the only ways to begin a job, for the player and for rivals. `JobTask.Aim` tells which of `Mark` and `Who` is the target. It returns an `Obstacle` that the UI turns into words. `Check`, `CheckPerson`, `CheckTruck`, `Chance`, `ChancePerson`, `ChanceTruck` and `PriceOf` never change state.
- `Stores` holds the guns, bombs and petrol of each family. `Armed` tells whether a soldier carries a gun. Guns enter the district only through the smuggler and the precinct armoury.
- Fear is kept per mark and per family and fades with time. A shop pays at most one `Protector`. Collections add dirty money.
- `MarkKind.Tenement` is a house of flats. It follows the shop rules: a `ShopDef` may name a `Protector` at the start, and that address then starts afraid of the family (`HabitFear` above its nerve).
- A `Witness` remembers its `Suspect` family, so heat goes to whoever did the job and not to the owner of the house.
- Finished jobs are written to the fixed `Reports` ring. `Reported` counts them all. Presentation reads new entries and never writes.
- Violence against a person is decided by a fight in `Skirmish.cs` and `Contracts.cs`. `ChancePerson` is only an estimate for the job board.
- A beating without an answer (a resident, a shopkeeper) is drawn from the job clock alone: `Tasks[i].Started` and `Ends`. Unity derives the stages standing, on the knees and on the ground from them, so every game speed shows the same choreography.
- `Foe` is the opponent in a street fight, `Cellar` the address of a prisoner and `Grudge` the enemy a family wants. All are -1 when empty.
- `Fighters[i].Feet` (`Hold`, `Dash`, `Advance`, `Rush`) is the footwork of a soldier. Unity animates it and never decides it. A soldier without a gun always fights with fists. An unarmed fighter is moved by `Brawl` every tick, so he follows a man who steps back between blows.
- Murdered soldiers are fatal casualties. The ambulance cannot save them.
- Rivals decide about jobs every `PlanTicks`, separately from the slower decision to take a business.

## Goods economy
- `DistrictSimulation.EnableEconomy` is optional. Without it the older fixed trade of the four sites runs unchanged.
- `EconomyRules` holds goods, trades and `TradeOf`, one trade index per mark or -1. Every mark has its own store room: read it with `Stock`, `StateOf`, `Missing` and `WorkDone`.
- `EarnerOf(mark)` is the owner of an address or the family that collects protection there. Suppliers and prices follow it, so taking protection changes who an address buys from. `SupplierOf` returns -1 for the wholesaler outside the district.
- Goods appear only from makers and the wholesaler. `Flows` counts what was made, imported, used and lost, and the tests check that the sums match.
- Truck destinations are marks. Use `PlaceName`, never `Catalog[...]`, for them.

## Family cars
- `EnableCars` is optional and comes before `EnableStreets`, because the street grid counts all vehicles. The baker enables it only for a district with jobs.
- `Cars` has `CarBook.Most` places per family. A place with `Family` -1 is empty. `CarVehicle(car)` is its entry in `Motions`, shared with trucks, patrol and ambulance.
- `AssignCar`, `BuyCar` and `Repair` change state and return an `Obstacle`. `CheckCar`, `CheckBuyCar` and `CheckRepair` only answer.
- A soldier with keys drives on their own when the way is long enough. `RideOf`, `SeatOf`, `PhaseOf`, `RideSince` and `RideUntil` tell Unity where everybody sits. Unity animates boarding and never decides it.
- All vehicles share `Driving.cs` and `RightOfWay.cs`. Parked cars and wrecks are always solid. Driving through another vehicle is the last way out of a jam.
- In a war, armed guards at a door of their family open fire on passing enemy cars (`PostReach`). `PostRest` is the average rest between two such shootings per family. Truce, alliance and Hold fire always prevent it.
- `StartJobOnCar` aims a job at the driver, or at whoever sits in the car or has its keys. `CheckCarTarget` only answers.
- `CarHits` is a fixed ring of bullets that hit cars, counted by `CarHitCount`. Dents, smoke, flying parts and tyre marks are drawn from it and from `CarHealth`, and never change the simulation.

## Residents
- `DistrictSimulation.EnableResidents` is optional and runs last. `Residents[i]` is one person for the whole game: name, birth year, home, work, look, `Life` and `Place`. IDs are never reused and the dead stay in the array.
- `CheckResident`, `ChanceResident` and `StartJobOnResident` are the resident versions of the job calls. A keeper behind the counter is reached through the job at their address, so there is one set of odds.
- `KeeperOf(mark)` is the person who runs an address. After a death another resident takes over. Read it each time and do not store it.
- What somebody saw is kept per witness and family until they die, are paid or are frightened. `WitnessesAgainst` and `CasesAgainst` count it. Open cases slow the decay of heat, lengthen sentences and raise bail.
- Only as many residents are outdoors as there are bodies in the crowd, and no two of them share a body.

## Presentation
- The city toolkit (`Workshop`, `Palette`, `Soundstage` and others, namespace `Breakwater`) lives in `Gameplay/Kit`. Its materials are in `_Project/Resources`.
- `Cutaway` dissolves houses between the camera and the street. Its shader is generated from the installed HDRP Lit shader by `Tools/Shaders/make_cutaway_shader.py`. Run that script again after an HDRP update, then Rossi/Kit/Build cutaway materials.
- `NearVehicles` stops drawing a vehicle while the camera is inside it. Only walls may move the camera.
- Crowd, traffic, rail, street service vehicles, daylight, blood and the sit-down scene only read simulation state. They never change money, stock, health or orders, and the graphics menu may thin them out freely.
- On the territory map only buildings take a colour. `TerritoryMap.Attacker` decides when a building shows two colours: a takeover, or a hostile job at a door that pays another family.
- `Overpass` leaves out the stretch of the elevated railway that stands between the camera and the street, trains included. `NearVehicles.Hides` tells whether a vehicle is left out, so the people in it are left out with it.
- The territory map (`TerritoryMap`, `MapView`, `TerritoryBoard`) only reads simulation state and gives orders through the same calls as the street. Its drawing pass runs for the player's camera alone. Reflection probes would otherwise photograph the map and darken the street.
- Planned map layers (value, heat, crime rate, economy, fear, police) are not built. Each should be a read-only number per address from the simulation and a colour scale in a ScriptableObject.
- Street services follow the simulated car positions. Ambient traffic has no simulation identity.
- `GraphicsSettingsManager` owns player choices and saves them as JSON in the persistent data folder. Other systems read its `Current` value or its change event.
- `MainCity.unity` is generated by the menu Rossi/Kit/Author MainCity scene. Change the authoring scripts, prefabs or data assets rather than the scene, because the next authoring run replaces manual edits.
