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

## Canvas Lab and RectTransform

Choose Scene → Create or edit canvas. Each scene has one screen-space Canvas. Select the root in Hierarchy to change its name, active menu, reference width and height or scale mode. Right-click the root or a widget to add a child. A selected widget can also be moved under a different Parent. Descendants inherit their parent rectangle and visibility. Removing a parent promotes its direct children. Escape or × leaves UI mode.

Drag the body to move it or drag a corner to resize it. The gold point is the pivot. Choose an Anchor preset in the inspector. Position is in reference units, with positive Y down. Pivot coordinates range from 0 to 1. The default −1 follows the anchor for compatibility. StretchTop, StretchMiddle and StretchBottom replace X and Width with Left and Right margins. StretchLeft, StretchCenter and StretchRight use Top and Bottom. StretchAll applies four margins. Reparenting keeps local field values. A hidden menu's widgets remain selectable via the hierarchy.

Fit uses the smaller dimension ratio. Fill uses the larger one. ConstantPixels ignores resolution. MatchWidthOrHeight uses geometric interpolation from width (Match = 0) to height (1). Defaults are Fit and 960 × 540. The preview uses the current scene panel size. The legacy font and preview dialog is available from the root. Existing flat widgets remain root children.

```csharp
var root = new Asteria.Widget {
    Name = "Header", Kind = Asteria.WidgetKind.Panel, Text = "",
    Anchor = Asteria.Anchor2D.StretchTop, Left = 20, Right = 20, Height = 72
};
var button = new Asteria.Widget {
    Name = "Speed", Text = "Speed", Anchor = Asteria.Anchor2D.Right, X = -12
};
Canvas.Widgets.Add(root);
Canvas.Widgets.Add(button);
Canvas.SetParent(button, root);
var rect = Canvas.Bounds(button, new System.Drawing.Size(1280, 720));
```

Use unique names for Find. Use Canvas.Bounds for nested rectangles. Canvas.SetParent rejects cycles and hierarchies deeper than 64. Parent names are editable and links use IDs. The Canvas Lab example binds Click in Walk.Start, detaches in Stop and updates a progress bar in Update. Open the .ely project, review its scripts, press F5 and click Speed. WASD moves the lantern. The compiled sample is a separate snapshot.

## Workspace

File → Project hub lists up to 15 local projects. The × removes only the recent entry. Launching with an .ely argument skips the hub. Window toggles the left and right panels or resets the workspace. The scene expand button collapses the bottom dock.

Ctrl-click or Shift-click sprites to build a selection. Drag a selected body to move the group. Ctrl+A selects editable objects when the scene has focus. Edit offers six edge and center alignments and two equal center distributions. Selection roots move together with descendants. Ctrl+C copies subtrees, Ctrl+V pastes into another scene of this project with a 16-unit offset. IDs, internal parent links, exact ID-valued component settings, sprite and sound references are remapped. Text names, external IDs and arbitrary source code are unchanged. The clipboard is local to the open project.

Window → Shortcuts and autosave lets you rebind twelve commands using Ctrl plus a letter and optional Shift. Ctrl+Z, Ctrl+Y and Ctrl+Shift+S are reserved. The recovery interval is 5–600 seconds (default 15). Background saves retain two snapshots of completed edits under LocalAppData/Asteria/Recovery. A clean save or normal close clears that session's recovery copies. After an unexpected exit, choose Recover draft in the hub, inspect the recovered copy, then Save As. No original is overwritten by autosave.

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

## Orchard Lab · tree placement and depth

Open Orchard Lab.ely and select Five trees under Brushes. Right-click → Edit, choose a variant and click Placement. Use the three tools beneath the preview. Drag the gold pivot to set a custom planting point, drag a green rectangle to size the solid hitbox or drag from the pivot to set the blue occupancy radius. Apply commits one edit. The preview crop and the game share the source sheet. Ignore transparent margins scans nonzero alpha inside the individual cell. Transparent padding remains part of the sprite's size. Presets include Center, Bottom center and Top center. Existing variants default to Legacy, which places by center and sorts by the bottom edge. Preset and custom pivots affect future placement and depth. The sprite transform still rotates around its center.

Scene → Layers and parallax enables Y sorting per scene layer. Placement also exposes this layer setting. Higher layers draw last. Within an enabled layer, greater world Y at the pivot draws last. Unanchored sprites use the bottom edge. Ties retain insertion order. Tile planes keep their existing order. The example places the lantern and trees on layer 3. Move with WASD and observe the optional OcclusionFade script.

Free and area modes compare placed pivot points on the same layer. Prevent overlap requires at least the sum of the two occupancy radii. Minimum distance adds a lower bound even with overlap prevention off. The larger requirement wins. Painted objects and sprites with an explicit positive occupancy radius participate. Ordinary backgrounds and tile cells do not. Collision and canopy size do not affect spacing. Red crosses are skipped. Each area candidate has up to 32 random attempts, so a crowded area can yield fewer trees. The area eraser only affects this brush on the active layer.

The wheel over the scene changes area radius by four world units per notch. Ctrl+wheel zooms. Outside area mode, wheel zooms normally. Area density multiplies Count and rounds to the nearest whole number, with halves rounded up. In free mode 50% doubles stroke spacing. Zero density prevents placement. Weights are relative when Randomize is on. Orchard Lab uses 4/3/2/1/0 for 40/30/20/10/0 percent. All-zero random weights skip painting. Turn Randomize off to select a specific variant manually, including one with zero weight.

The minus beside the variant list removes only the selected variant. The last removal leaves an empty reusable brush. Press + to refill it or Ctrl+Z to undo. Existing trees keep their sprite crop, scripts, hitbox and saved pivot. Changes to a variant apply to new trees.

```csharp
scene.SetYSorting(3, true);
var brush = new SceneBrush { Layer = 3, PreventOverlap = true, MinimumDistance = 42, Density = 100 };
brush.AddSheet(image, 5, 1);
var tree = brush.Variants[0];
tree.Pivot = BrushPivot.BottomCenter;
tree.IgnoreTransparentMargins = true;
tree.OccupancyRadius = 24;
var placed = tree.Create(project, brush, 320, 180);
scene.Items.Add(placed);
```

The SDK exposes Item.PlacementPoint, Item.SortY and SceneBrush.Probability. Create constructs an item at a requested pivot. Spacing rejection belongs to editor painting and does not run automatically in direct SDK calls.

## Sprite sheets · local development

In Brushes, click + to create a brush or use + beside the variants to append cells. Select one image, enter Columns and Rows and inspect the grid before applying. For five trees in one row use 5 × 1. For a vertical strip use 1 × 5. The default 1 × 1 keeps the full sprite. Sheets support up to 256 cells, including transparent cells, with no padding or gutters. Prefabs use their own art.

Open Brush Lab Sheets.ely and choose Five trees. Area mode shows three crosses. Click to place, right-click to erase, or switch to Free for single trees. Double-click the card and choose each variant to paint its trunk box. Weights, dimensions, scripts and colliders are independent for free and area placements. Grid mode uses tile collision. Changing a variant affects future stamps only.

In C#, call `brush.AddSheet(image, 5, 1)` on a SceneBrush with an image asset from the project. This appends variants in row order. Each placed sprite references a single-frame Sheet clip sharing the source image. Replacing the clip or playing another animation changes the visible frame. Keep the original sheet layout when updating the PNG.

## Brush dock

Click a thumbnail in Brushes to select and start painting. The small icon identifies free, grid or area mode. The opposite corner shows a symbol or variant count. Right-click a brush card to edit, rename, duplicate or delete it. Delete applies only to the focused brush card. Duplicating creates separate settings and variants using the original assets. Deleting stops painting and keeps placed objects, map cells and resources. Ctrl+Z and Ctrl+Y undo and redo these edits. Right-click an image in the library tree or thumbnail strip to create a brush, append variants, insert a sprite or replace one selected sprite. Brush destinations include their gallery position, mode and layer to distinguish repeated names. Replacement preserves geometry, colliders and scripts and clears the default animation selection without deleting clips. Double-click to inspect a variant. Click the large + to choose an image or prefab, name, badge, mode and layer. The smaller + beside the variant selector adds another image. Use the Brush and Variant buttons to switch settings.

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

## Brush folders

Set `brush.Folder = "Meadow/Trees";` on a SceneBrush. The default empty string means the gallery root. Paths use / and are independent of asset locations. Parent folders are inferred. Project.BrushFolders also stores explicit folders, including empty ones. Use the path list or the up arrow to navigate. + Folder creates a subfolder and + Brush uses the current folder. Use the dots to rename or move the current folder or remove an empty folder. Right-click a card and select Move to folder to relocate it. Undo and redo preserve brush IDs and painted objects.

## Local development runtime update

Use the DLL from the same kit as the editor. Replace lib/Asteria.Runtime.dll in a separate SDK project, rebuild and copy the new output together with all dependencies. Re-export editor games. Embedded runtimes do not update when the editor is installed. Project.Load supports legacy .ely and folder manifests. See Folders.md for original Aseprite files and opt-in migration.

Game2D.RenderCandidates counts the broad-phase candidates. DrawnSprites reports sprite submissions, not opaque pixels. CulledSprites counts render rejections and does not include every disabled object. Read after Draw. The index still validates mutable sprite positions and layers. Off-screen movement, active scripts, animation, collision and triggers can still cost time. Infinite worlds retain scripted objects and the current camera target. Streaming limits residency, not movement.

For a Behaviour on the character, avoid clamping to SceneWidth or SceneHeight in an infinite scene. Avoid resetting camera smoothing every update. Do not enable KeyboardControl as well as a script that handles the same action.

```cs
public override void Start()
{
    Camera.Follow(Self);
    Camera.Snap();
    Self.PlayAnimation("Idle");
}

public override void Update(float dt)
{
    if (Camera.Target != Self) Camera.Follow(Self);
    Move(4 * Input.Axis("Left", "Right"), 4 * Input.Axis("Up", "Down"));
}
```

The example uses a fixed step in pixels. For variable step speed, accumulate fractional movement and apply integer deltas. Self.PlayAnimation returns false when the clip is missing. Imported tag names become clips. Asset.Slices exposes X, Y, Width, Height, Frame, HasPivot and absolute PivotX and PivotY for each slice key. Use FolderProject.UsesLibraryPaths to check for format 2.

## Infinite World (local 0.2-dev)

Choose Scene setup > Infinite World. Width and height are reference dimensions. Drag with the middle button to pan, scroll to zoom and use the existing tile, object and prefab tools. The camera can follow a designated object or start at signed coordinates (-1 means automatic center on that axis). Fixed Size remains the default. A conversion to fixed bounds is refused if it would clip authored centers or cells.

```csharp
var scene = new Scene {
    Name = "World", InfiniteWorld = true,
    TileSize = 32, ChunkTiles = 32, ActiveRadius = 1, PreloadRadius = 2
};
var address = scene.ChunkAt(-1, 1024); // (-1, 1)
```

TileSize (4–1024 px) sets the default for new brushes and planes. ChunkTiles (4–256) sets the number of base tiles per side. ChunkPixels is their product. Existing maps retain their own cell size. ActiveRadius (1–8) and PreloadRadius (active through 12) are square radii in chunks. The camera enlarges the active area when required for coverage and adds the requested preload margin. Game2D.ActiveChunks and ResidentChunks count nonempty pages. Resident includes pending jobs. Behaviour.InfiniteWorld indicates that SceneWidth and SceneHeight are reference dimensions only. Custom scripts should avoid clamping to those dimensions.

A folder project stores occupied pages in Scenes/<scene name>/Chunks/<x>_<y>.xml. The scene index preserves draw order. Save still serializes and checks the project before writing only changed files. Cleared tracked pages are archived under Library/Retired. Single-file XML, undo snapshots and compressed exports remain self-contained. Use FolderProject.Create and FolderProject.Open for incremental files.

The editor retains editable source data. Runtime paging uses an in-memory source index, not on-demand disk reads. Workers materialize static sprites and tile copies. A cold teleport can wait for a required page so colliders are ready. Distant simulation copies leave physics and drawing. Serialized static object state is compressed in memory for return during that session. Tile edits belong to the editor. No automatic gameplay save is performed. Scripted, moving, linked, camera-targeted and oversized objects remain resident. Static objects outside the active area are not available to Find. Use a component on objects needing continuous logic. Keep collisions near the tracked view and avoid teleporting a body independently of the camera. Large parallax displacements may require a larger preload and active radius.

Coordinates use integer pixels and camera-relative projection. This is a continuous sparse plane with a practical precision envelope of about ±8.3 million pixels per axis, not arbitrary precision. Limit each infinite plane to four million cells and each rectangle stroke to 65,536 cells. Project XML and memory limits may be reached first. Very large projects still incur initial parsing, indexing and editor history costs.

## Navigation and hierarchy

Infinite World starts at one screen pixel per world pixel in the editor. Use the wheel to zoom around the cursor (3.125%–12800%), middle drag to pan, F to frame the selected object and Home to reset. Use Ctrl+wheel during area painting. Scene > Game camera controls the separate play viewport. Set width and height to zero for the infinite default of 960 × 540. Explicit values, including 8000, are honored. Game zoom is separate and remains 100–1600%.

Select the intended object and choose Scene > Keyboard and follow selection, then F5. This enables KeyboardControl and CameraTarget and assigns Camera.TargetId. It does not disable other controllers. Use Scene > Game camera > Use selection alone for a scripted mover. Default actions use WASD or arrows. Game2D.Step now applies KeyboardControl at four pixels per step. Avoid a second movement script on the same controller.

Hierarchy > + Create adds a sprite or prefab from the library, Canvas or a UI widget. Use branch arrows to collapse children. Search reveals matching descendants with ancestors. In view filters sprite bounds against the editor viewport, retaining parents for context. Clear filters to see Canvas and offscreen objects. Click a project folder to browse, or a named brush folder to descend. Up returns to the parent. + Folder creates a directory.
## Library Objects
Editor Objects are single-item prefabs. Use unique template names for Spawn. Instances have separate state and share script definitions. Changes to an editor project require rebuilding the exported player.
