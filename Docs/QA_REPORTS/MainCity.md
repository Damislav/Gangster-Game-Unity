# Rossi Dynasty | MainCity verification

20 December 2026. Playable in the editor. Not yet built as a Windows player and not yet played from start to finish by a person.

## Scope

`Assets/_Project/Scenes/MainCity.unity`, its city kit, street life, emergency services, interface and settings menu. The older `LittleItaly.unity` was opened and run with the new interface without errors. The scene file is unchanged.

## Automated checks

| Check | Result |
| --- | --- |
| `dotnet test Tests/MafiaSim.Tests` | 43 passed, 0 failed, 0 skipped |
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
- Missing from the master plan: lawyers, courthouse and trials, radio and newspapers, church, dismemberment, further districts, third-person control, planar and ray-traced reflections. NWH Vehicle Physics 2 is not installed, so road users are kinematic. Animancer is in `Assets/Plugins`, but no script uses it yet. Characters use Unity Playables with PuppetMaster.
