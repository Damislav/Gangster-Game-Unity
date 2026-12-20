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
- Each site has at most one `Witness`: Free, Running, Calling, then Silenced or Reported. The first shot starts the run to the nearest telephone outside `PhoneSafety`. `Intercept` sends a soldier after the witness. Hush money is paid in clean dollars. Threats cost police attention instead.
- A completed call adds police attention to the attacker and half of it to the owner, then dispatches the one patrol car. Officers end the fight and book one attacker. A bribed captain ends the fight without an arrest.
- A soldier at zero health stays on the street as Bleeding. `BleedOut` holds the tick of death. The ambulance waits until the shooting near the patient has stopped, then moves the patient through Aboard to Ward.
- Death never changes the length of the crew arrays. A recruit takes over the same crew ID with a new name, so every array keyed by crew ID stays valid.
- `UpgradeCompound` uses one-based tiers in `FamilyLedger` and zero-based `EmergencyRules.Tiers`. Higher tiers shorten hospital time and add police attention decay.

## Jobs and equipment
- `DistrictSimulation.EnableJobs` is optional and runs after `EnableEmergency`. Scenarios without it behave as before, and every soldier there counts as armed.
- A `Mark` is an address where a job can happen. Marks list the sites first, in building order, then the small shops. Arrays indexed by mark, such as `Witnesses`, cover both.
- `JobKind` values are stable: they index `JobRules.Jobs` and match the order of `Data/Jobs`. Add new kinds at the end.
- `StartJob` is the only way to begin a job, for the player and for rivals. It returns an `Obstacle` that the UI turns into words. `Check`, `Chance` and `PriceOf` never change state.
- `Stores` holds the guns, bombs and petrol of each family. `Armed` tells whether a soldier carries a gun. Guns enter the district only through the smuggler and the precinct armoury.
- Fear is kept per mark and per family and fades with time. A shop pays at most one `Protector`. Collections add dirty money.
- A `Witness` remembers its `Suspect` family, so heat goes to whoever did the job and not to the owner of the house.
- Finished jobs are written to the fixed `Reports` ring. `Reported` counts them all. Presentation reads new entries and never writes.
- Murdered soldiers are fatal casualties. The ambulance cannot save them.
- Rivals decide about jobs every `PlanTicks`, separately from the slower decision to take a business.

## Presentation
- Crowd, traffic, rail, street service vehicles, daylight, blood and the sit-down scene only read simulation state. They never change money, stock, health or orders, and the graphics menu may thin them out freely.
- Street services follow the simulated car positions. Ambient traffic has no simulation identity.
- `GraphicsSettingsManager` owns player choices and saves them as JSON in the persistent data folder. Other systems read its `Current` value or its change event.
- `MainCity.unity` is generated by the menu Rossi/Kit/Author MainCity scene. Change the authoring scripts, prefabs or data assets rather than the scene, because the next authoring run replaces manual edits.
