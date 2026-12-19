# Rossi Dynasty | Little Italy verification

19 December 2026. Ready with limitations for a local Windows prototype.

## Evidence

- Unity 6000.7.0f1 compiled the scripts. The enabled scene and sole reported Windows build input were Assets/_Project/Scenes/LittleItaly.unity. Both Panel Settings and UXML references are present, as are 8 front references, 5 crew, 5 selection rings and 4 vehicle slots. No missing metadata or duplicate asset GUIDs were detected.
- `dotnet test Tests/MafiaSim.Tests --no-restore -v minimal --logger "trx;LogFileName=LittleItaly.trx" --results-directory Builds/Tests` passed 14 cases with no failures or skips. The clock, input validation, held orders during pause, speed equivalence, reassignment, trade, finite stock, dispatch, bail, bribes, exposure, loss and victory were exercised. The sustained trade test measured zero managed allocations in that specific simulation loop. This does not measure Unity presentation costs.
- In Play Mode the frame counter advanced in the background. The first strategy session exercised crew selection and a roof cutaway. The next session opened paused at 18:00. Orders to operate the distillery, club and grocery plus a guard at the club produced 15 deliveries, three grocery sales and 9 heat after 869 ticks. Console errors were zero.
- An independent simulation constructed by CatalogBaker with the actual Inspector data reached Established at 128 simulated seconds, with 42 deliveries, 14 speakeasy sales, $596 washed and 5 heat. This was an automated economy test with collection orders. A complete human playthrough remains unverified.
- Windows x64 build d30bd9316367 succeeded in 215.9 seconds. 233,292,816 bytes reported. All 210 build warnings were attributed to shader variants in the installed com.unity.ai.inference package. No build errors. The isolated Windows player ran with Direct3D 12 for 13.5 seconds before the test process was stopped. Startup recorded an unavailable D3D12 info queue and repeated runtime reflection system assignment. No exceptions were logged. Interactive verification was in the editor.
- Editor state restored to stopped with background override and auto-tick disabled. The new scene is active and saved. Changes to settings are the enabled build scene and screen-space reflection support in HDRP High Fidelity. Unity also registered its App UI object in EditorBuildSettings during import. The existing Input System actions and sample scene were retained.
- Earlier visual work lives in Assets/Breakwater and Assets/Scenes/Breakwater.unity. The reusable render, sound and secondary motion components are shared. The tactical game has a separate time source, economy and command view. The city is authored in editable prefabs, with ScriptableObject data chosen by the user. No third-party Unity packages were added. NUnit and its adapter were restored for the external .NET test project.

## Visual review

The visual direction is wet 1930s Little Italy, warm lights, slate streets and a dark ledger with brass edging. Ratings below are subjective observations of the two tactical review passes, on a five-point scale. The current slice uses one dusk lighting setup on the tested GPU.

| Aspect | First | Revised | Observation |
| --- | --- | --- | --- |
| Palette | 4 | 4 | Gold accents, cooler asphalt and lit windows |
| Uniformity | 3 | 3 | Hand-built silhouettes and temporary 3D assets |
| Lighting | 3 | 4 | Raised sky fill and warmer overhead light |
| Silhouette | 3 | 3 | Selection rings and individual portraits help identify the small models |
| UI | 3 | 4 | Readable cash, orders, clock and live inspector at 3840 × 2160 |
| Feedback | 3 | 3 | Selection tint, route motion, operator status, till and heat change |

Recent captures in Builds include Rossi.png and Active.png. Cutaway.png shows the interior during the earlier pass. The UI was checked in the actual Game view and through Pipeline state queries. No separate mock UI test package was installed. Other resolutions, multi-family soak tests, hardware comparisons and the later roadmap systems are outside these results.

## References

The design source is the user's New-Gangstr-Game folder, especially mafia_game_master_plan.md, gpt_astra_agent_specs.md, the project role briefs and the supplied design images. Guidance used for the work included Unity onboarding, feature implementation, build validation, the Unity CLI and UI Toolkit guides. The craft references consulted were art-direction, scene-lighting, camera-rigs, placeholder-assets, character-motion, playable-loop, game-feel, vfx, game-audio, game-shell and visual-scorecard. HDRP-specific types were checked against the installed package source. UI Toolkit PanelRenderer callback and PanelSettings signatures were checked against UnityEngine.UIElementsModule.xml and the live editor because the matching online reference pages were unavailable. Other documentation consulted included Cinemachine camera and follow guidance, Unity trigger configuration and the installed Unity Pipeline capture, script, wait and build command references.
