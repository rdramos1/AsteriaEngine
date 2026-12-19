# Astéria Engine @VERSION@ • Editor manual

## Projects and recovery

File → New project creates a scene between 128 and 8192 pixels per axis. Ctrl+O opens an .ely file. Ctrl+S saves all scenes, embedded assets and scripts. Ctrl+Shift+S saves a separate copy. Review old projects in a new file first. Saving from an older editor can discard newer fields.

The editor detects conflicting changes from another window. Save As preserves both copies. Use File → Recover draft to open a local snapshot as a new project. Restore previous version reads the last successful backup. Drafts are periodic and may not contain your most recent edits.

## Undo, redo and history

Ctrl+Z and Ctrl+Y undo and redo. Edit → Edit history lists steps for the current session. Jump to a step to inspect it. Making a new change after undo removes later steps. Storage is bounded by a memory budget and an 80-state limit. Dragging an object or painting continuously counts as one operation.

## Assets and prefabs

Import PNG, JPEG, BMP, GIF, PCM WAV or C# files. Create folders, search the library and drag assets into folders. Double-click to insert an image, preview audio or edit a script. Drop a script on a scene object to attach it. Use Where is this used before replacing an asset. The editor checks frame grids before replacing sprite sheets.

Create a prefab from a selection. Double-click its thumbnail to instantiate it. Apply to prefab updates linked instances across scenes, preserving names, transforms and layers but replacing other local settings. Revert restores the template. Unlink keeps the current sprite. Prefabs represent one object and cannot nest.

## Selecting and transforming

Drag the center to move, a corner to resize and the circle above the selection to rotate. The inspector edits name, center, dimensions, angle and layer. Ctrl+D duplicates and Delete removes the selection. Toggle the 20-pixel grid with G. Use the wheel to zoom around the pointer, middle drag to pan, F to frame the selected item and Home to fit the scene.

## Scenes and camera

Scene → Name and dimensions changes the world size. Duplicate scene copies the contents and reconnects the camera. Choose which scene starts in the exported game. Verify LoadScene calls when renaming or deleting scenes.

Scene → Game camera provides a live preview. Set the viewport size or use zero to follow the scene size. Pick a named object, use the primary target or fix the center. Use selection targets the selected object. Adjust zoom, offsets, smoothing in milliseconds and the dead zone on each axis. Edge margins restrict movement. The frame is hidden initially. Choose Show camera frame to see it and change its color and opacity. It is excluded from exports.

## Layers and filters

Higher layer numbers draw in front. Layers control visibility, locking, opacity and parallax. At 100% the layer follows the world. At 0% it stays on screen. Keep collision layers at 100%. Use the sharp pixel filter for retro sprites or disable it for smoothing. The camera preview does not save settings until Apply.

## Animation

Select an object and open Animation. Choose a sheet or image sequence. Enter columns and rows and select cells, or add the whole sheet in row order. Reorder frames and set durations in milliseconds. Choose loop or ping-pong. Select a starting clip if needed. Preview before applying. Reimporting an incompatible image is rejected.

## Tilemap painting

Press B to open the tilemap. Choose a map, active layer, square cell size, brush image and sheet grid. Select a crop and rotation and toggle Solid tile. Give the brush a name and save it. Double-click a palette entry to paint. Editing or removing a saved brush does not alter painted tiles.

Left drag paints, right drag erases and Shift fills or clears a rectangle. Ctrl-click samples the active layer. R rotates the brush. Esc exits painting. A plane holds up to 65,536 tiles. Changing cell size affects the whole linked map. Delete layer removes the indicated plane of that map.

## Overlapping tiles

Paint sea on layer 0. On the same map switch to layer 1 and paint a transparent PNG such as a buoy. The lower layer remains visible through transparent pixels. Opaque pixels cover it. The red tint marks solids while painting. Collision covers the entire cell independently on each plane. Removing one solid does not remove the other. Use undo or a previous backup to recover tiles overwritten by older builds.

## Components and scripts

Choose Components for keyboard movement, camera targeting or optional startup audio. New objects do not require a demo role. Use + New to create a C# component, + Attach to link it and Fields to configure public values. Right-click components to change order, enable, disable or detach them. Compile checks code. Ctrl+S applies changes to the project. Save the project in the main window too.

Opening a project does not run its scripts. F5 and export require trust confirmation for linked code. Scripts run with local file and network permissions. There is no sandbox. Never approve unreviewed scripts. Reused compiled modules do not bypass consent.

## Controls, audio and physics

Game → Input actions provides primary and alternate key or mouse bindings. Click a binding and press a key. Esc cancels. Game → Audio mixer controls master volume and four channels. Select an optional audio source or request a WAV by name in C#.

Enable Collidable for both participants. Use a trigger for non-blocking events. Adjust the collider size and offset separately from the artwork. The body panel offers manual, kinematic and dynamic modes, boxes and circles, velocity, gravity, mass, drag, bounce and collision masks. Rotating a sprite does not rotate its collision box. Dynamic bodies use scene gravity.

## Debugging and metrics

F5 starts play. Esc stops and restores the editable scene. F6 toggles pause, F7 advances a frame while paused, F8 shows metrics, F9 opens the console and F10 inspects live objects. Inspection pauses the game and restores the previous pause state. The inspector shows primitive fields, contacts, input and animation state.

Game → Export last session metrics writes up to 600 samples to CSV. Logic and drawing times are measured separately. They do not measure monitor refresh or hardware latency. Use Ctrl+F and F3 in the script editor or built-in reference. F1 opens contextual help.

## Export

Build and run compiles enabled scripts and embeds the runtime, scenes and assets in a Windows executable. Run the exported file with --verify to load assets and draw scenes without executing project components. This verifies packaging, not the behavior of untrusted scripts. The target computer needs .NET Framework.

## Examples and test tools

Moonlit Cove uses a player boat and independent crystal components. A crystal requests Bell.wav, awards one point and completes its goal once. In Star Route collect three prisms in each scene. Sky Gardens uses A and D to move and Space or Z to jump.

For a separate test directory, launch the editor with --test, --measure, --filters, --stability, --workshop, --crossings or --jumps. The last four accept a positive count. They use built-in examples. Use tools/Audit.ps1 to check a crossings or jumps CSV. Do not compare an automated simulation rate to a monitor frame rate.

## Editor language

Choose **Window → Language → Português (Brasil)**. To switch back choose **Janela → Idioma → English**. The editor starts in English unless a preference exists in `%LOCALAPPDATA%\Asteria\editor-language.txt`. Project data, scripts, games, documentation and SDK stay independent of this setting. Existing log entries, compiler diagnostics and system dialogs retain their original or system language.

## Folder projects

Use File → Save as folder and choose an empty directory. A small .ely manifest opens the folder. Legacy single-file projects remain readable. See [Folder projects](./Folders.md) for conversion, API and conflict handling.

## Entities

Select a sprite, then Scene → Hierarchy and groups or Inspector → Components. Set the parent, local X/Y and angle, tag, comma-separated groups and Enabled. The inspector shows world coordinates. Use Item.SetParent(parent), SetWorld(x,y), LocalX, LocalY, LocalRotation and ActiveInHierarchy. Parenting inherits translation and rotation with integer rounding. Size is independent. Removing a parent detaches children. Prefer physics bodies on roots. Disabled branches skip drawing, movement updates and physics. Start/Stop still own the scene lifetime.

Attach and remove C# components in the inspector. Space toggles a selected link. From Behaviour use WithTag("enemy"), InGroup("team"), Spawn("Bullet",x,y), Destroy(target).

## Game canvas

Game → Game canvas previews the current scene. Add a widget and choose Kind (Button, Text, Image, Bar, Panel). Anchor sets alignment. X and Y are offsets at 960×540, automatically scaled. ImageId accepts a sprite ID or name. Tint is an HTML color. Clear Text for an empty bar. Value ranges from 0 to 1. A blank Menu is always visible. OpenMenu switches on click. One trusted regular TrueType font can be embedded per scene. Respect font licensing.

```cs
game.Canvas.Widgets.Add(new Asteria.Widget { Name="Pause", Text="Pause", Anchor=Asteria.Anchor2D.TopRight, OpenMenu="pause" });
game.Canvas.Click += w => Console.WriteLine(w.Name);
```

Use after Game2D.Start or access Canvas from Behaviour.Start. Enter and Leave report hover. A custom host forwards Pointer(point,size,down) on press/release and Hover(point,size) on movement. Built-in windows do this automatically. Property names in the grid match the English API.

## Animator

Select a sprite and open Scene → Animator. States are evaluated from the first row. Name each, optionally specify an existing Clip, Speed (0–16), DurationMs (8–3600000) and Loop. Transitions run in row order after sampling. Choose Greater, Less, Equal or AfterEnd. Define Keyframes with State, Ms, Property and Value. LocalX, LocalY, LocalRotation, Width and Height interpolate linearly. Event keys emit Signal. Select a state to scrub its timeline or toggle Preview. Gold marks indicate keys. Preview shows one state and samples sprite frames up to one minute. Use F5 for transitions.

```cs
Self.Animator.Signal += name => { if (name=="step") PlayAudio("Step.wav"); };
Self.Animator.Set("speed", 3f);
```

Use Signal in Start and set parameters in Update. Scripts receive runtime copies. Clip playback and state duration are independent.

## Scripting and editor panels

Run sdk/InstallCompiler.ps1 once for the optional pinned Microsoft Roslyn 4.12 toolset. Projects still target the Windows .NET Framework runtime. Without it the legacy compiler remains available. During a saved folder play session edit a linked .cs externally and press Ctrl+Shift+R. Review changes before confirming execution. Compilation and field binding precede replacement. The same entity and compatible public scalar fields survive. Stop releases old subscriptions. OnReload on the new instance replaces Start. Private state and delegates are not migrated. Trusted constructors and callbacks may have side effects that cannot be rolled back. Stop and restart after structural changes.

Window → Open plugin panel loads one trusted DLL implementing Asteria.IEditorPanel against Asteria.Runtime.dll. Create receives a detached Project snapshot and returns a WinForms Control. The panel has full user permissions. There is no automatic plugin discovery.

## Explorer and hierarchy

Select a folder to narrow thumbnails. Click the path to go up. Multi-word search matches names and paths across folders. Escape clears the search. Hover a thumbnail to check its path. Right-click a hierarchy item or press F2 to rename and replace its base sprite without losing ID or components. Active animation frames still override the base image.

Scene → Create or edit canvas adds one named canvas per scene on Apply. Double-click it or a nested widget to edit. A script can bind data in Update with Canvas.Find("Health").Value = health / 100f. Subscribe to Canvas.Click in Start and unsubscribe in Stop.

## Library selection and folders

Ctrl-click toggles an asset. Shift-click extends a range from the anchor in the current tree or thumbnail order. Ctrl+Shift-click adds a range. Ctrl+A in the tree selects files under expanded folders, including rows outside the viewport. In the thumbnails it selects the current folder or filtered results. Text fields keep their own shortcuts. Folders are destinations, not members of a file selection.

Drag a selected image, WAV, script or prefab onto a folder. Hold near the top or bottom edge to scroll continuously. Pause over a collapsed folder away from the edge to expand it. The highlighted arrow identifies the drop target. Alternatively use the context menu → Move to folder or Ctrl+Shift+M. The up arrow, Backspace and Alt+Up navigate to the parent. Clicking the path also goes up.

Moving a batch updates virtual library paths as one history entry. Existing IDs and script links remain intact. A duplicate name cancels the whole move. Ctrl+Z and Ctrl+Y undo and redo the batch. Save with Ctrl+S. Physical files stay in the ID directories under Assets. Scene placement via dragging accepts one resource at a time.

## Brush dock

Click a thumbnail in Brushes to select and start painting. The small icon identifies free, grid or area mode. The opposite corner shows a symbol or variant count. Right-click the card or choose Edit to change brush properties. Double-click to inspect a variant. Click the large + to choose an image or prefab, name, badge, mode and layer. The smaller + beside the variant selector adds another image. Use the Brush and Variant buttons to switch settings.

Area shows three X marks by default. Their locations and variants are retained until the stamp is placed. Radius is 8–512 world pixels. Count is 1–32 per stamp. Set Spacing to the distance in world pixels between applications during a drag. Scatter only applies to Free. Area tries up to 32 candidate centers per mark to reduce overlaps on the same layer. Dense scenes, large art and map edges can force overlaps. The preview uses object centers and axis-aligned dimensions. Right-drag erases centers within the circle for the same brush and layer only. Locked and hidden layers reject painting. Esc stops. Ctrl+Z undoes a whole stroke, Ctrl+Y restores it.

Set Randomize and per-variant Weight for weighted selection. Set Randomize off to use the selected variant. Grid mode uses a matching layer and cell size with the existing tile controls. Free mode keeps single placements. Old .ely brushes open as Free or Grid. The SDK stores SceneBrush.Mode, Radius, Amount, Symbol and Variants on Project.SceneBrushes. These are editor settings. Games render the painted objects and cells.

For each free variant drag a rectangle over its preview. A green box sets Solid and OverrideCollider. Uncheck Solid to disable the override box. Leave OverrideCollider off to preserve the original prefab shape. Changes affect future placements. Import OcclusionFade.cs and select it below the preview or attach it to a prefab. Set TargetName or TargetTag in Fields, or use the default Player. The upper visual region fades to FadedOpacity and restores on exit. UpperPercent and FadeSeconds are independent of the solid box. This example assumes axis-aligned art. Scripts receive ordinary Item.Opacity (0–100).

## Dense scenes

Project.LoadForPlay(path, 64) reads a folder manifest or legacy snapshot. It retains encoded resources, decoding images when first requested. The default budget is 64 MiB of decoded pixels plus an independent 64 MiB GPU texture budget. An oversized image may exceed the limit until the next request. Do not keep references to streamed bitmaps. The editor and Project.Load still eagerly validate images. Use the regular loader for editing and rebuild SDK code after the Asset.Image field-to-property change.

Game2D.SpatialCulling defaults to true. A 256-pixel grid filters draw candidates in scenes with at least 384 objects. Large sprites and parallax layers stay eligible. RenderCandidates reports the broad-phase count. Culling does not suspend simulation. Movement checks still scan objects and heavy scripts or collisions can dominate frame time. The supported path is single-threaded drawing.

The optional Lantern Grove example uses weighted vegetation brushes. WASD or arrows move the lantern. Click Speed to toggle movement speed. Walk behind the trees and compare their faded upper region to the solid trunk. In the editor choose Brushes → Edit, then drag on a variant preview. To generate the built-in example from a source build run the editor with --grove in a short, writable directory. It creates a unique output folder.

## Rendering

Game → Graphics and materials enables OpenGL in Play and Windows builds. It is opt-in. Use a #RRGGBB sprite tint. Radius enables one radial light at LightX/LightY or Follow (object name). Ambient controls base brightness. Shadows are offset silhouettes. Particles emits up to 2048 glowing squares. Shader is the body of GLSL 1.20 vec4 material(vec4 color, vec2 uv) with premultiplied color. Default is return color; . Review shader code before use. Exposure and Vignette apply in a second pass. UI stays sharp above it.

Set Scene.Graphics.OpenGL before starting or game.GraphicsOptions.OpenGL during play. Read Game2D.Backend and DrawCalls after drawing. Adjacent sprites and tiles sharing a texture batch together. The Windows compatibility context uses framebuffer readback for WinForms composition. The editor viewport and fallback use GDI+ without GPU effects.



