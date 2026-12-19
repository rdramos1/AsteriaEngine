# Astéria SDK • Windows C# games

Read VERSION for the kit version. No engine source, editor or online feed is required. Use Windows x64, the .NET Framework 4.x compiler in Framework64 and PowerShell 7. Use C# 5 for the default compiler. Optional InstallCompiler.ps1 downloads the pinned Microsoft Roslyn toolchain to the local user profile for newer language syntax. The target runtime stays .NET Framework. Game.csproj targets .NET Framework 4.0 for IDE integration. BuildGame.ps1 uses the installed compiler directly.

## Create an independent project

Extract the ZIP into a new directory and run these commands there.

```powershell
if (Test-Path ../MyGame) { throw 'Choose a new directory' }
Copy-Item ./Template ../MyGame -Recurse
Set-Location ../MyGame
./BuildGame.ps1 -Test
./BuildGame.ps1 -Play
./BuildGame.ps1 -Export -Test
```

Edit src/Program.cs and add more .cs files under src. Each project carries its own lib/Asteria.Runtime.dll. Keep it beside bin/Game.exe in development. The standalone dist/Game.exe embeds the game assembly and runtime. Ship additional files opened from disk separately. Resolve paths from AppDomain.CurrentDomain.BaseDirectory. External assets are not bundled by this script.

-Test runs your program with --test and expects exit code zero without opening a window. The runner stops a test after 60 seconds. Only run code you trust. The game has your local account permissions.

## Orion Beacon

Open Orion and run ./BuildGame.ps1 -Play. Use WASD or the arrow keys to fly through three gold signals. Escape closes the window. The example generates art in memory, checks triggers, updates the score and draws an overlay. The test path automatically flies the route and checks the rendered image and victory.

## External API

Import System, System.IO and Asteria. Project, Scene, Item, Asset and ControlAction are global types. Use [STAThread] on the entry point for windowed play. The example below requires Boat.png in the working directory and the Movement class from Template.

```csharp
var p = new Project();
p.Scenes.Add(new Scene { Name = "Harbor", Width = 960, Height = 540 });
p.Add("Boat.png", File.ReadAllBytes("Boat.png"), false);
var boat = p.Place(0, 120, 270, 64, 40, 1, null);
boat.CameraTarget = boat.Collidable = true;
using (var game = new Game2D(p)) {
    game.Attach("Boat", () => new Movement());
    game.Run("My game");
}
```

Project.Place takes the asset index, center X and Y, pixel width and height, layer and optional legacy role. The default Name comes from the image filename. Use Add(name, bytes, true) for PCM WAV audio. Item.Name, Width, Height, Layer and Rotation replace the former localized properties.

| Member | Usage |
|---|---|
| new Game2D(project) | Supply at least one scene. Configure controls and assets before starting. The caller owns the project and its images. |
| Attach(name, factory) | Before Start, register a factory returning a new Behaviour for each matching object. Names are case-sensitive. |
| Start() | Copies scene objects, initializes physics and camera and calls components. Run and Step also start automatically. |
| Run(title, width, height) | WinForms window at 60 simulation steps per second. Default size is 960 × 540. Esc closes it. |
| SetKey(Keys.Right, true) | Feed key presses for tests. Pass false to release. Import System.Windows.Forms for Keys. |
| Step(1f/60) | Advance without a window. Pass a positive duration up to 0.25 seconds. |
| Draw(graphics, size) | Draw into a Graphics target. Overlay receives Graphics and Size after scene rendering. |
| Find(name) | First active matching object or null. Edit runtime copies while playing. |
| LoadScene(name) | Returns false for missing scenes. Switches at the next Step and resets score. |
| Score, Result, Hud, Input, Camera | Inspect current state. Disable Hud.AutomaticVictory to control the ending. |
| Muted, Logger, Dispose() | Suppress new sounds, redirect logs and release runtime resources. Use a using block. |

## Components

Override Start, Update(float dt), FixedUpdate(float step) and Stop. Use Self, Player, Move(dx,dy), Input.Axis("Left","Right") and Input.Pressed("Jump"). Enable Collidable on both items and IsTrigger on the sensor. OnTriggerEnter(Item other) reports entry. OnCollisionEnter(Contact2D contact) reports a solid impact.

RegisterGoal and CompleteGoal manage progress. AddScore(1) awards a point separately. PlayAudio("Bell.wav") requests a project resource. DestroySelf queues removal. Emit and OnEvent send and receive messages. Spawn finds a prefab by simple name.

Project.Load(file) reads .ely project data. External games do not compile embedded script text, bind inspector links automatically or apply inspector overrides. Register compiled classes with Attach. The editor's legacy role automation, debug controls and default HUD rendering are not automatic here. PauseEditor sends a log message. API-editor.md describes the editor scripting surface.

## Update the dependency

Extract a newer SDK in a separate directory. Close the game and run the following from the new kit.

```powershell
./Update.ps1 -Project ../MyGame
Set-Location ../MyGame
./BuildGame.ps1 -Test -Export
```

The updater replaces lib/Asteria.Runtime.dll and lib/VERSION and keeps one copy of the previous DLL as lib/Asteria.Runtime.dll.previous. To roll back, use the earlier kit. Your source and build tools remain unchanged. For a legacy localized project, read Migration.md and start with a fresh Template before copying your game code.

## Handoff to another developer

Extract AsteriaSDK.zip, read README.md and copy Template to a new game project. Use lib/Asteria.Runtime.dll without modifying engine code. Keep the --test path and run BuildGame.ps1 -Test -Export. Deliver the independent project, standalone executable and any required assets.

## Folder projects

Use File → Save as folder and choose an empty directory. A small .ely manifest opens the folder. Legacy single-file projects remain readable. See [Folder projects](Folders.md) for conversion, API and conflict handling.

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
