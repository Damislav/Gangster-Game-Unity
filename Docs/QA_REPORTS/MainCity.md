# Rossi Dynasty | MainCity verification

20 December 2026. Playable in the editor. Not yet built as a Windows player and not yet played from start to finish by a person.

## Scope

`Assets/_Project/Scenes/MainCity.unity`, its city kit, street life, emergency services, interface and settings menu. The older `LittleItaly.unity` was opened and run with the new interface without errors. The scene file is unchanged.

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
- **Frame time after this pass is not known.** During the measurement another program used 98 % of the graphics card and nearly all memory (476 ms per frame at 8x). The game's own scripts took 1.5 ms per frame. Repeat with `Rossi/Review/Capture scale` while nothing else is running. The table further down is from before this pass.
- PuppetMaster prints "velocity of a kinematic body" warnings when a wounded soldier is hidden or falls. They come from the plugin and have no visible effect.

## Automated checks

| Check | Result |
| --- | --- |
| `dotnet test Tests/MafiaSim.Tests` | 66 passed, 0 failed, 0 skipped |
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
