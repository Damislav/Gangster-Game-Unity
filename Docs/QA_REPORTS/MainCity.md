# Rossi Dynasty | MainCity verification

24 December 2026. Playable in the editor. Not yet built as a Windows player and not yet played from start to finish by a person.

## Scope

`Assets/_Project/Scenes/MainCity.unity`, its city kit, street life, emergency services, interface and settings menu. The older `LittleItaly.unity` was opened and run with the new interface without errors. The scene file is unchanged.

## Goods, mixed buildings, period interface and family cars (24 December 2026)

| Check | Result |
| :--- | :--- |
| Simulation tests | 169, all pass |
| Traffic, 120 new runs of 30 minutes with every vehicle | No permanent jam, worst standstill 98 s, 5 overlaps, the longest 5.5 s |
| Car fights at war, 100 evenings of ten minutes | 1.3 per evening, an explosion in about one evening of four. No shot during a truce |
| A car fight without any help from the test | Filmed twice in play mode: once the car fled damaged, once it burned and exploded |
| Interface at 1080p, 1440p, 4K and 1920x1200 (`Capture sizes`) | 15 pictures, everything behaved |
| Clicks on buildings | 160 of 160 right |
| Frame time, nine street and map views at 2560x1440 in the editor | Median 7.1 to 13.7 ms, slowest 5 % 7.4 to 22.6 ms |
| Managed memory per frame at 8x | 6.6 to 7.6 KB, of which the game's own scripts 0.2 to 0.3 KB. The rest is HDRP |
| Buying a car with the button, two soldiers in one car, marks on street and map, winning screen | Checked in play mode |
| `LittleItaly.unity` | Runs without errors, scene file unchanged. It has no cars, because it has no street grid |

**Difficulty.** `EconomyTests.Compare` (run by hand) plays 200 varied evenings per case. The hasty player wins 74 % without goods and cars and 71 % with both, the careful one 43 % and 40 %, an idle one never. After the car fights were added: 70 % and 40 %. An older version of this test attacked at the same second in every evening, so one fight decided all of them and its numbers meant nothing.

Fixed in this pass:
- **The elevated railway covered the picture** when the camera came down beside it. `Overpass` now leaves out the stretch in the way and keeps its shadow.
- **Bullet trails looked like planks.** They are short streaks now, about two pixels wide at any height.
- **Two vehicles could stay inside each other for 35.6 s.** New random seeds showed it. When the one that drives out is stopped by something else, the other one now leaves.
- **Damaged cars showed almost no smoke.** Smoke and steam are denser and also come per metre driven.
- **The wet street could flash white at dusk** after 8x or a jump of the camera. Older reflection images now fade with the evening. The biggest step in brightness went from 66.6 to 10.5.
- **A car could disappear while its driver stayed in the air.** Cars and riders now hide together.

Open:
- Frame time after the car fights was not measured, because another program used the computer.
- A towed wreck simply vanishes. All shop windows show the same bottles. Some street lamps cover letters of the signs.

## Whole buildings, job picker and bodies pass (23 December 2026)

Measured in play mode in MainCity with the review tools in `Rossi/Review`.

| Check | Before | After |
| :--- | :--- | :--- |
| Flicker while zooming in (worst frame-to-frame jump, three addresses) | Rossi House 24, Distillery 32, Conti Tailoring 79 | 6, 19, 24. Median about 1 everywhere |
| Planted foot of a walking civilian (median slide) | 1.23 m/s | 0.11 m/s |
| Planted foot of a running soldier at 1x | not measured | 0.86 m/s, the toe rolling while the heel lifts. Run stride matches the body speed |
| `Capture controls` on a fresh game | 7 problems | 15 pictures, everything behaved |
| Frame time at 1x and 8x, street camera | | 10.4 ms and 16.6 ms mean, no garbage collections |
| Simulation tests | 119 | 120, all pass |

- **Flicker.** The camera flew through the glowing heads of street lamps when zooming in on the pavement. Lamps carry `LensClearance` and are drawn as shadow only while the lens is inside them, like parked cars already were. The building cut-away is off: houses stay whole.
- **Sliding.** Walking and running loops now turn exactly as far as the body moved (`BodyMotion`). Pedestrians who were walked by hand kept a frozen graph after going back to game time; the graph now restarts.
- **Fists.** `Capture fists` films a beating, broken knees and a fist fight. A beating without an answer goes standing, kneeling, on the ground with kicks, then the victim gets up. Broken knees use the bat. In a fist fight an unarmed soldier now follows a man who steps back; before, he punched the air between blows.
- **Picking.** With a job armed, the mouse prefers whoever under it can take the job, so our own man in front no longer hides the target behind him.
- **Buildings.** Every address, including 24 tenements, is outlined as a whole building and opens a card with owner, protection, fear and the people inside.

## Orders, named people, ambulance and camera pass

| Check | Result |
| --- | --- |
| `dotnet test Tests/MafiaSim.Tests` | 119 passed, 0 failed |
| Three-click orders, box select, name cards, person menu, witness list (`Capture controls`) | 14 steps, all behaved |
| Residents | 460 named people. Talk, threat, beating, kidnapping at gunpoint, murder and the successor of a dead shopkeeper filmed |
| Ambulance | Arrives about 37 s after the fall in the film, body lifted at 44 s, chalk outline stays. Longest rescue in the tests 56 s |
| Trucks, four at once, 87 game seconds | 0 U-turns, at most 30 degrees of turn per half second |
| Crates | 1.47 x 0.90 x 0.73 m and 1.90 x 1.00 x 0.60 m, checked beside people |
| 8x frame time, editor | Median 16.1 ms at 6 m and at 45 m, slowest 1 % 30.1 and 28.6 ms |
| Older `LittleItaly.unity` | Runs, scene file unchanged |

Fixed in this pass:
- **Houses vanished or left floating window frames when zooming in.** They now dissolve from the roof to a low dark base in 0.38 s. A fast zoom opens them ahead of the camera.
- **The close camera knew only two streets**, so nobody on the other avenues could be followed. It now uses the whole street grid.
- **The camera showed the inside of passing streetcars and parked trucks.** Such a vehicle is not drawn while the camera is in it. Its shadow stays.
- **Healthy men with red faces.** A blood splash meant for a wall landed on the next man. Only houses catch it now.
- **Odds covered the house names on the map**, and speech bubbles disappeared when the speaker's head was above the screen.
- **Garbled interface text after a code reload.** The fonts from the last session are found again by name.

Open:
- Keys, clicks and drags were simulated. Nobody has judged the feel with a real mouse yet.
- The full kidnapping, from the hold-up to the cellar, succeeded for a rival soldier. For a civilian only the hold-up was filmed, because that attempt failed by its odds. The tests cover the rest.
- Open witness cases pile up for a violent player while heat still falls to zero. Raise `heatPercent` in `Neighbourhood.asset` if that feels too kind.
- In a stress test vehicles overlap 0.3 % of the time, and a truck can touch a streetcar.
- The siren and other new sounds play without errors, but nobody has listened to them yet.
- The stretcher bearers have no carrying pose for their hands.
- `Author MainCity scene` was changed for the new parts but not run again. MainCity was wired directly.

## Territory map, jobs on people and fights pass

| Check | Result |
| --- | --- |
| `dotnet test Tests/MafiaSim.Tests` | 83 passed, 0 failed |
| Promised odds against simulated fights | Beat up 83 % promised, 96 % won. Kill 86 and 91. Break knees 60 and 71. Kidnap 97 and 100. The board is a little careful |
| Longest gunfight in the soak test | 19 s |
| Map frame time, editor, 1101 x 594 | 6.9 ms at 124 m, 7.0 ms on the street (144 Hz limit) |
| 8x frame time, editor | Median 16.2 ms at 6 m and 15.5 ms at 45 m, slowest 1 % 29.5 and 27.1 ms |
| Four play sessions in a row, both scenes | No exceptions, text correct |

Seen in play mode, filmed by the Rossi/Review menus: rise to the map and landing, colour flood when a business changes hands, attack stripes, job board for a person on the map, fist fight, gunfight with men changing cover, ambush of a truck ($96 of goods), bodyguard, kidnapping with raised hands, prisoner led home, rescue from a rival cellar, revenge.

Fixed in this pass:
- **Street almost black for two seconds after leaving the map.** Reflection probes photographed the painted map. The map is now drawn for the player's camera only.
- **Garbled text on the second Play without a code change.** The interface fonts are now kept between sessions together with their material and letter texture.
- **Passing cars pushed the close camera to the ground.** Only walls block it now.
- **Crew cards could not be dragged onto the map**, although the hint asks for it. Checked with pointer events sent into the running interface, for a place and for a person.
- **Rivals had the names of our crew.** They have their own in `Little Italy.asset`, field Rivals.

Open:
- Keys and mouse were simulated. Nobody has played the map with a real mouse yet.
- `Capture screens` needs the Unity window in front, because Unity drops simulated keys in the background. The ledger, police file, settings and sit-down were not photographed again in this pass.
- An alarm covers the upper edge of the map.
- `Assets/NWH` was downloaded by the owner and stopped the whole project from compiling on Unity 6.7. Old API calls in it were updated (instance IDs, rigidbody damping and velocity, physics material names). It is not integrated and not committed.

## Jobs, equipment and scale pass

| Check | Result |
| --- | --- |
| Job rules (`JobTests.cs`) | 23 new tests, all pass |
| Idle player, 4 simulated evenings | Loses every business. Rivals protect 1.1 to 2.8 shops on average |
| Scripted player that guards the grocery and extorts shops, 8 evenings | Keeps 1 business in all 8, 2.7 to 4.7 shops pay, washes $483 to $901. Reaches the deadline without winning |
| People | Head joints 1.55 to 1.68 m above the pavement when standing, model scale 1.00 |
| Street photographed from 3.2, 6, 12, 22, 45 and 90 m | People, doors, lamps and shop goods keep believable sizes |

The scripted player is simple and never attacks, so these numbers do not show how hard the game is for a person.

Fixed in this pass:
- **Garbled HUD spacing** after several play sessions in one editor run. `Typeface` left its runtime fonts in memory each time. It now removes the old ones.
- **Whole screen smeared** when the camera moved. Camera motion blur is off, only fast people and cars blur slightly.
- **Rivals ignored small shops.** They now plan jobs on their own, faster rhythm.

Open:
- **Frame time after this pass was not known at the time** (see the 8x row above for the later result). During the measurement another program used 98 % of the graphics card and nearly all memory (476 ms per frame at 8x). The game's own scripts took 1.5 ms per frame. Repeat with `Rossi/Review/Capture scale` while nothing else is running. The table further down is from before this pass.
- PuppetMaster prints "velocity of a kinematic body" warnings when a wounded soldier is hidden or falls. They come from the plugin and have no visible effect.

## Automated checks

| Check | Result |
| --- | --- |
| `dotnet test Tests/MafiaSim.Tests` before the jobs pass | 66 passed, 0 failed, 0 skipped |
| Compilation in Unity 6000.7.0f1 | No errors |
| One evening at 8x up to 21:23, with a takeover | 0 errors or exceptions, game still undecided |
| An earlier evening at 8x up to about 22:54 | 0 errors or exceptions, 10 patrol and 16 ambulance trips |

## Checked by eye in play mode

- Witness runs, telephones, patrol car arrives, attacker is booked at the precinct. Ambulance collects the wounded after the shooting.
- Ledger, police file, settings, controls and the sit-down with its three cameras, opened with real key presses.
- Elevated trains, streetcar, freight trucks, pedestrians and traffic. The mail plane exists in the scene but was not seen in flight.
- Selection ring and blood marks at golden hour and at night.
- Dusk at 8x without stopping, photographed at 19:59, 20:17, 20:29 and 20:53. Road reflections follow the light without white glare.

## Defects found and fixed in this pass

- **Dark squares around blood.** The decal applied its wet shine to the whole projection box. It now follows the shape of the blood. The baked colour was also close to black and is now red.
- **Selection ring faint at sunset.** The ring ignores camera exposure and keeps one brightness all evening.
- **Reflections refreshed eight times as often at 8x.** Probes now refresh at most twice per real second, nearest first.
- **Wrong witness chased.** With several witnesses on the street, the R key picked the last one in the list. Each selected soldier now runs after the closest one. Confirmed in play mode with two witnesses.
- **Cloth cost at high speed.** Pedestrian cloth moves only near the camera focus and its step is capped.

## Frame time

Editor, RTX 5070 Ti, camera at 30 m. Frame values are averages over a few seconds. The Game view changed size during the second run, so compare only rows with equal size.

| Situation | Before | After |
| --- | --- | --- |
| 1x, quiet street, 1100 x 553 | 12.2 ms | 12.0 ms |
| 1x, gunfight, 1100 x 553 | 15.2 ms | 12.0 ms |
| 8x, gunfight | 22.9 ms (size not recorded) | 17.1 ms at 1918 x 927 |
| 8x, 3840 x 2160 | not measured | 24.0 ms |

The longest single frames at 8x were 97 to 154 ms. The Game view was resized in the same period, which may explain them. One earlier 664 ms pause did not return in a later 42 second run at 8x and its cause is unknown.

About 8.5 KB per frame is allocated in the editor. The amount is the same with the director component switched off and while paused, so it does not come from the director loop. The source was not traced further, and the measurement was made after the match had ended.

## Open points

- A passing vehicle can vanish for a single frame at the edge of the picture (seen once while zooming at Conti Tailoring).
- A plain walking order still stops at Mulberry Street and its cross street. A soldier on a job at one of the outer tenements (Baxter, Mott, Hester, Broome) was not filmed yet.
- Running feet keep a small toe roll. Foot-locking IK would remove it.

- No play mode tests. `com.unity.test-framework` is not in the package manifest.
- An idle player loses a business within the first half hour of game time with the current rival aggression. Values are `stillAggression` and `diningAggression` in `Little Italy.asset`.
- Frame time in a standalone player is unknown.
- Missing from the master plan: lawyers, courthouse and trials, radio and newspapers, church, dismemberment, further districts, third-person control, planar and ray-traced reflections. NWH Vehicle Physics 2 is deferred by decision, so road users stay kinematic for now. Animancer is in `Assets/Plugins`, but no script uses it yet. Characters use Unity Playables with PuppetMaster.

## Decisions

- Unity 6000.7 LTS (6.7) stays the target. The project does not move back to 6.3.
- NWH Vehicle Physics 2 is skipped for now. It is downloaded but not integrated.
- Animancer 7.4.2 failed to compile under Unity 6.7 because `Serialization.ObjectReference.cs` used the removed `int` instance-ID APIs. The file now stores an `EntityId` with `GetEntityId` and `EntityIdToObject`. This is a local change to vendor code, so the same edit is needed again after any Animancer update.

## Animancer compile check

After the change, the editor reported zero compile errors and zero console warnings. Animancer's analyzer warnings from an earlier compile are no longer shown.
