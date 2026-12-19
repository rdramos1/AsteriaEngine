# Astéria preview verification

The 0.1.12 Windows preview is distributed beside older sessions. Run Distribution/Editor/AsteriaEngine.exe with its matching DLL. Open Distribution/Grove/Grove.ely with File → Open project and review the two C# scripts before F5. The folder and standalone game are separate deliverables. Use the standalone game's --verify mode to validate resources and draw a scene without executing project scripts.

## What was exercised

- 0.1.10 — 233 checks including F2 art replacement, undo/redo, named canvas children and persistence.
- 0.1.11 — 239 checks including free placement, variant box, weighted grid variants, reopen and undo/redo.
- 0.1.12 — 245 checks including lazy image loading, cache eviction, off-camera collisions and movement across spatial buckets.
- The extracted SDK compiles Template and Orion both with a separate DLL and as embedded Windows executables. Its C# probe covers the optional tag-driven opacity script and restoration.
- Hidden Grove run — actual canopy fade and restore, unchanged solid trunk, widget click and speed binding. Standalone validation uses a fresh process. The normal interactive loop was not manually play-tested.
- Hidden OpenGL run — AMD Radeon RX 7600, compatibility context 4.6, six draw calls for twelve sprites including post-processing. Pixel probes verified custom GLSL and exposure. A compilation failure switched to GDI+.

## Dense scene measurements

Two hidden runs on the development machine, each with 10,002 objects, 60 draws per mode and a 640 × 360 viewport. The indexed candidate set contained 70 objects. The two rendered PNGs matched byte for byte in each run.

| Run | Full traversal, ms/frame | Indexed, ms/frame |
| --- | ---: | ---: |
| 1 | 4.077 | 3.799 |
| 2 | 4.076 | 4.101 |

These are GDI+ draw times, excluding simulation. No consistent throughput improvement was established. The index still checks object transforms. It reduces downstream draw candidates without dropping scripts or physics. The decoded image and GPU cache budgets exclude encoded project data, audio and framebuffers. A single oversized image can exceed the budget. The editor still eagerly decodes editable images.

## Boundaries

On Windows, the script toolchain is optionally Roslyn 4.12 targeting .NET Framework. This is not a migration of the engine to modern .NET. Hot reload is an explicit trusted operation for existing scripts. Runtime side effects cannot be undone. Plugin panels are trusted in-process WinForms controls using snapshots. The animator uses state and transition tables with a timeline. There is one canvas and one font per scene. Property names in technical grids are English. Native dialogs and diagnostics may follow the OS language. GPU mode uses readback and one dynamic light with offset silhouettes. GDI+ omits GPU-only effects. The free brush uses axis-aligned boxes and preserves prefab colliders unless overridden. The fade script assumes unrotated art and a stable target.

Only the 0.1.x previews are tagged. A prior local development executable may already be open with a provisional 0.2 label. Its session and project data are not changed by the side-by-side build.
