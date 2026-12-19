# Gangster-Game-Unity

Inspected 2026-12-19 in C:\Game Projects\Unity Projects\Gangster-Game-Unity. The initial main branch has no commits. The original template is backed up locally in Builds/TemplateBeforeBreakwater.zip.

## Confirmed baseline
- ProjectVersion.txt pins Unity 6000.7.0f1 (ea2b73bb28cf). GraphicsSettings and QualitySettings select HDRP High Fidelity. The live editor confirmed this.
- Packages/manifest.json and packages-lock.json show registry packages including HDRP 17.7, Cinemachine 6.7, Input System 6.7, Timeline, Unity Pipeline 1.2 and transitive Test Framework. No embedded or Git packages. ProjectSettings.asset enables only the new input backend. Assets/InputSystem_Actions.inputactions defines Player and UI maps.
- Assets/Scenes/SampleScene.unity contains a camera, sun, lighting sky and global volume. EditorBuildSettings.asset initially named a missing OutdoorsScene with SampleScene's GUID. Assets/Settings contains HDRP assets. Assets/TutorialInfo contains template readme scripts only.
- No game architecture, project coding standard, test assemblies, networking, authored models, or reference material found. Default Assembly-CSharp and editor assemblies. Target and distribution requirements unspecified. Windows x64 assumed for local validation.
- Unity MCP unavailable. The installed Unity CLI connects through the local Pipeline package. Editor status, console, script evaluation, capture, play mode and build commands are available.

## Current game
- The sole enabled scene is Assets/_Project/Scenes/LittleItaly.unity. The editor-created district has eight editable fronts, five crew members and four delivery vehicles. It starts in tactical view, paused. The original template and the earlier Breakwater scene are outside the build list.
- Assets/_Project/Core is MafiaSim.Core, a pure C# assembly. CatalogBaker reads Inspector assets once. LittleItaly controls the clock, camera and view synchronization. UI Toolkit uses a Panel Renderer, Command.uxml and tokens.uss. The bridge and presentation are in the default game assembly for this slice.
- Assets/Breakwater provides the shared HDRP material library, custom geometry helpers, rain, secondary motion and sound synthesis. Keep these shared assets when working on the strategy scene.
- Tests/MafiaSim.Tests compiles the core directly under .NET 10. Run dotnet test Tests/MafiaSim.Tests. See Docs/ARCHITECTURE_CONTRACTS.md and Docs/RossiDynasty.md for the simulation boundaries and controls.
