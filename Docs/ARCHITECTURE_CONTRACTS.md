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
