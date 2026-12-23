# Canvas and workspace · local 0.2-dev checkpoint

Local working tree based on c957a36, tag v0.1.15. Keep all development files local. No release, commit, push or tag. The editable project is Distribution/Canvas Lab/Canvas Lab.ely. Its Build directory contains a single executable. Preview includes real editor captures at 1440 × 900 and 1200 × 780, the project hub and a 1280 × 720 SDK capture using the exported game data and Walk script. Use the Canvas link by Hierarchy, then select Skyline or Speed. See Manual.md for interaction and API details.

## Results

* Evidence/canvas-regression.log records 271 successful checks including recovery, history, language, assets, scripts and standalone players. Two editor-only changes followed, adding the Canvas shortcut and remembering a newly saved folder. Evidence/canvas-final.log records 14 focused checks on the final build. Evidence/workspace-checks.log records 12 additional checks with tools/WorkspaceChecks.cs. The workspace probe compiles the generated editor files with that extra entry point and runs in a separate test directory.
* Evidence/canvas-gpu.log records six GPU checks. One compares every pixel of a partially transferred frame to a full read after position, opacity and rotation changes. Evidence/canvas-export.log records an SDK harness loading the compressed scene and compiled Walk.cs from the generated Canvas Lab.exe. The standalone player verification loads assets and renders without executing scripts. In the trusted harness, the nested button updates the speed and bar. The SDK package script extracted the kit outside the project, checked UI geometry, inherited visibility and click dispatch, and built and ran Template and Orion in both normal and standalone modes. See Evidence/canvas-sdk.log.
* The installed executable and runtime matched Distribution/Editor, the Start menu shortcut and current-user .ely open command point to the installed Asteria.exe. No user project was migrated.
* Rebuild with Build.ps1 -SideBySide, then sdk/Package.ps1 -SideBySide. For isolated checks run AsteriaEngine.exe with --layout or --gpu in an empty, writable working directory. Each run writes a new sample with fresh IDs. Keep existing edited samples intact.

## OpenGL performance

A paired comparison of the previous local development DLL and this runtime used tools/TreeBench.cs, Brush Lab Area, 12 warmups followed by 80 measured frames at 960 × 540 on AMD Radeon RX 7600 OpenGL 4.6. Draw time in milliseconds includes the CPU image transfer and Canvas. Particle animation remains enabled. The moving case updates the lantern position every frame with a following light. Raw logs are Evidence/canvas-before-*.log and Evidence/canvas-after-*.log.

| Trees | Fade | Stationary before → after | Moving before → after |
|---|---|---|---|
| 5 | Off | 3.051 → 2.371 | 2.905 → 2.863 |
| 5 | On | 3.639 → 2.486 | 2.939 → 2.904 |
| 250 | Off | 4.674 → 3.769 | 4.140 → 4.162 |
| 250 | On | 4.748 → 3.700 | 4.138 → 4.128 |

The default shader tracks changed rectangles and transfers their union to a persistent pixel buffer. New textures, lighting changes, custom shaders, changes to grading and oversized command streams use a full transfer. Neutral grading skips the extra pass. With a moving light, differences were within about 0.05 ms. This comparison measures offscreen frame cost, not monitor FPS. Partial readback still synchronizes with the GPU.

## Scope

One screen-space Canvas per scene, up to 64 nested levels. Sprite groups support translation, alignment, distribution and copy across scenes of one project. Name-based script lookups remain the developer's responsibility. Shortcuts cover twelve commands. Background recovery saves completed changes to separate drafts while editing. The final two editor-only changes were covered by focused tests, not a second complete regression run.
