# Astéria Engine @VERSION@ • Editor manual

## Projects and recovery

File → New project creates a scene between 128 and 8192 pixels per axis. Ctrl+O opens an .ely file. Ctrl+S saves all scenes, embedded assets and scripts. Ctrl+Shift+S saves a separate copy. Review old projects in a new file first. Saving from an older editor can discard newer fields.

The editor detects conflicting changes from another window. Save As preserves both copies. Use File → Recover draft to open a local snapshot as a new project. Restore previous version reads the last successful backup. Drafts are periodic and may not contain your most recent edits.

## Undo, redo and history

Ctrl+Z and Ctrl+Y undo and redo. Edit → Edit history lists steps for the current session. Jump to a step to inspect it. Making a new change after undo removes later steps. Storage is bounded by a memory budget and an 80-state limit. Dragging an object or painting continuously counts as one operation.

## Assets and prefabs

Import PNG, JPEG, BMP, GIF, PCM WAV or C# files. Create folders, search the library and drag assets into folders. Double-click to insert an image, preview audio or edit a script. Drop a script on a scene object to attach it. Use Where is this used before replacing an asset. The editor checks frame grids before replacing sprite sheets.

Import an image, open the destination folder in Library and click **+ Object** or right-click empty space and choose **New object…**. To reuse an existing sprite, right-click its row in **Hierarchy** and select **Save as object…**. Choose a name and an existing Library folder, then click **Save object**. The original stays in place with its own name, ID and settings. Only that item links to the new card. Its children remain in the scene. For an already linked item, this replaces its link without editing the previous model or its other instances. A duplicate name in the destination folder blocks saving. Cancel leaves the scene unchanged. Undo and redo cover the new card and link together. Drag the card to place more copies and save the project to persist changes.

 Both commands produce a reusable single-object prefab. Child hierarchies and nested templates are not included.

Double-click the diamond card to edit an isolated draft. Choose a sprite and size, set up movement, collision, rigid body, animation clips and Animator. Use **+ Attach** for an existing component or **+ C# script** for a new class. Apply script edits in the code window, then save the object. Cancel discards the draft. Save the project to persist it. Shared script edits affect every user of that script, including duplicates. Only run trusted code.

Drag the card into the scene for each independent instance. Right-click to insert, duplicate, move or rename. Resource IDs survive moves and renames. Update literal paths or names in C# manually. In-use resources are protected from deletion.

Saving a model alone leaves existing instances as they are. Select **Update linked instances in all scenes** when saving or use **Update linked instances…** on the card to propagate changes. Position, rotation, layer, name and parent stay local. Other overrides are detected by comparing values with the previous defaults. Matching values inherit updates. Components, physics settings and animation data are compared as groups, so changing one entry can keep the entire corresponding group local. Undo or redo the update as one operation. Apply to prefab uses the selected instance as the new model. Revert resets custom settings and Unlink breaks the connection.

## Selecting and transforming

Drag the center to move, a corner to resize and the circle above the selection to rotate. The inspector edits name, center, dimensions, angle and layer. Ctrl+D duplicates and Delete removes the selection. Toggle the 20-pixel grid with G. Use the wheel to zoom around the pointer, middle drag to pan, F to frame the selected item and Home to fit the scene.

## Scenes and camera

Scene → Name and dimensions changes the world size. Duplicate scene copies the contents and reconnects the camera. Choose which scene starts in the exported game. Verify LoadScene calls when renaming or deleting scenes.

Scene → Game camera provides a live preview. Set the viewport size or use zero to follow the scene size. Pick a named object, use the primary target or fix the center. Use selection targets the selected object. Adjust zoom, offsets, smoothing in milliseconds and the dead zone on each axis. Edge margins restrict movement. The frame is hidden initially. Choose Show camera frame to see it and change its color and opacity. It is excluded from exports.

## Layers and filters

Higher layer numbers draw in front. Layers control visibility, locking, opacity and parallax. At 100% the layer follows the world. At 0% it stays on screen. Keep collision layers at 100%. Use the sharp pixel filter for retro sprites or disable it for smoothing. The camera preview does not save settings until Apply.

## Animation

Select an object and open Animation. Choose a sheet or image sequence. Enter columns and rows and select cells, or add the whole sheet in row order. Reorder frames and set durations in milliseconds. Choose loop or ping-pong. Select a starting clip if needed. Preview before applying. Reimporting an incompatible image is rejected.

## Objects panel

**Objects** lists only the objects of the game and has its own folders. Images, sounds and scripts stay in the **Library**. Importing an Aseprite file does not create an object by itself.

Click **+ Object** or right-click an empty area. Choose a name, an image and a starting point: empty, scenery to paint, terrain or character. If the image is an animation strip, the frames are found for you.

Right-click the object and use **Add**. Content, animation and scripts are added one at a time, and each becomes its own node. Collider, rigid body, animator, autotiling and brush exist once per object. Double-click a node to configure it. The star marks the main content. When there is more than one content, the brush draws one by its chance.

Every object has an ID and everything it places keeps that ID. After a change choose **Object only** or **Change all**. Items you edited by hand keep those edits unless you ask to overwrite them. **Update all with this ID** repeats the update at any time.

## Painting with an object

Click an object that has a brush. Left paints, right erases and Esc stops. The bar over the scene offers one per click, scatter in an area, fill a rectangle, fill a circle and snap to the grid. Terrain has one tile, big brush, rectangle, circle and bucket. The wheel changes the brush size. The preview shows what will be placed.

### Natural brushes

A natural brush grows woods, edges and clearings by itself. Drag to grow, right button to erase. The pattern belongs to the place: painting again adds nothing, and a higher Density % fills the gaps. **Contents** in the paint bar turns each kind on or off, and – / + changes how much of it appears. The eraser only takes what is on.

**Seed** changes where everything grows. The same seed always gives the same places and 0 is the original pattern. **New** draws another one, and **Always random** draws a new seed after every stroke. **Whole map** paints everything the brush can reach, starts over, or erases all of it, always as one undo step.

Turn it on for any object brush in **Settings → Natural (patches and clearings)**. **Grows only on** keeps it on one autotile object, away from water, paths, ramps and the edge of cliffs. Its layer starts sorting by height, so put the character on the same layer to walk behind and in front of the trees.

## Selecting in the scene

Drag from an empty spot to select with a box. The buttons beside the scene name, or V, M and N, switch between move, box and selection brush. With the box, Shift adds and Ctrl takes out. With the brush, the right button takes out and the wheel changes the size. A background that surrounds the whole box is left out. Drag a selected item to move the group.

## Autotiling

Add **Autotiling** to an object. Sheets with transparent edges are recognized, including tile size. Otherwise set the tile size, click the first tile and use **3 × 3** or **4 × 4**, or click the sides of each tile that connect to a neighbor. The center turns a tile on or off. Use sides and corners for sheets with inner corners. When a combination is missing, the closest tile is used. Autotiles are map cells, so they use the image and the collider of the object, but do not run its scripts, animation or rigid body.

**Blending two paths.** In the Autotiling window, **Paint below it** chooses another terrain object. Painting this one then also lays the other under it, on its own map. Use it for loose stones over dirt: the dirt continues under the stones and the edges mix. Both need the same size in the scene. Erasing the top one leaves the one below.

**Fences in 8 directions.** Choose **8 directions, for fences** in Connections. A post also connects to the one across its corner when both cells beside that corner are empty. The sheet has 8 x 8 cells: 47 posts and then the 15 corners that the slanted rails cross in the empty cells. An 8 x 8 sheet in the standard order is filled in by itself. By hand, click the center of a tile once for a post, again for a cell between posts (blue), and a third time to turn it off. The cells between posts never block and come and go with the posts.

**High ground.** Some sheets also bring a raised block, a cliff and ramps. They are recognized too and stay in the same object, with the same ID. The paint bar then shows **Ground**, **High** and **Ramp**. High ground is stored in its own map above the ground of the same layer. The cliff appears below it by itself, stands on grass where a lower map has a tile and in water where it has none, and changes when the ground changes. A ramp goes beside the lowest row of a high ground, and its side is chosen for you. When the autotile also has a ramp image (`RampImage` in the object file, 8 x 5 cells), ramps go in eight directions: click on any side or corner, in front or behind. Ramps side by side join into a wide one. Erase the ground above to remove a cliff. **Blocks** makes the cliff and the borders stop whoever walks, while ramps stay open. When a sheet is not recognized, click a tile in the Autotiling window and choose **Top**, **Cliff**, **In water**, **Left ramp** or **Right ramp**. The top uses a 4 × 4 block and the cliff is one tile high.

**Low steps and storeys.** An autotile with a second image for short cliffs (`Low` in the object file, same number of columns and rows as the ground) shows **Low** in the paint bar. Nobody is stopped by a low step unless `Block` is on. **Storey** says how many are under it: 1 stands on the ground, 2 on top of 1. Tall and low ones can be mixed. Each storey is kept in its own map, drawn from the lowest up. The right button erases what is seen, whatever the storey, and Ctrl + click picks its kind and storey.

## Graphics and shaders

Game → Graphics and materials turns on OpenGL for the scene and shows a live preview. Set darkness, light, shadows, brightness and corners with the sliders. Choose a ready shader and its strength or edit the GLSL code. The code receives color, already multiplied by alpha, and uv, and returns the final color. TIME holds seconds and SCREEN the screen size. Errors appear below the code. Effects show in the preview and in the running game, not in the editor scene. Changing any effect turns the graphics card on by itself. Clear the box at the top to turn the effects off.

## Tilemaps from older projects

Tilemaps painted in earlier versions keep working. The painting window left the interface. Choose a map, active layer, square cell size, brush image and sheet grid. Select a crop and rotation and toggle Solid tile. Give the brush a name and save it. Double-click a palette entry to paint. Editing or removing a saved brush does not alter painted tiles.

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

## Working together with Git

The **Git** tab uses the Git installed on the computer. Accounts and passwords are never typed in the editor: the first time, Git opens its own sign-in window.

1. Create an empty repository on any Git service and copy its address.
2. In the Git tab click **Start here**, write your name and paste the address.
3. Mark what you want, write what changed and click **Send**. It saves the project, runs git add, commit and push, and shows every answer in the Console.
4. The other person installs Astéria, clicks **Download from Git…** in the project hub and pastes the same address.
5. **Receive** brings the other person's work. With **Receive by itself** on, the project updates alone within a minute when you have nothing unsaved or unsent. Otherwise the tab only warns you.

Two people can edit the same scene. Objects, tiles, scripts lists and settings are joined by their IDs. When both change the same value, yours stays, the Console says so and the other version is kept in Library/Conflicts. For images and scripts changed by both, the editor asks which one stays. If the versions cannot be joined, the merge is undone and the project stays as it was. .gitattributes tells Git to leave project files to the editor, so join them here and not on the website.

Pressing ••• shows the address, the history, the status, a plain git add and **Send this version of the editor to the team**. That puts the editor in the Engine folder of the project. After receiving it, the others are asked before anything is installed.

## Project folders and copying

**Assets on disk is the Library.** A folder project keeps every image, sound and script under Assets with the same folders and names shown in the editor. Files and folders created, moved, renamed, edited or deleted in Windows appear in the open editor within a few seconds, without losing unsaved work. IDs follow a file that is moved or renamed. A deleted file that is still used stays in the project and is written again on save. If it disappears while the editor is closed, a magenta stand-in is shown until the file returns. Changes made in the editor reach the disk when you save.

Older projects kept each file in a coded folder. The editor offers to reorganize them when they open, or later in File → Organize project folders. IDs and links do not change. The old layout stays in the Library folder of the project, inside **Old layout** and the date, and can be opened on its own.

**Copy, cut, paste and duplicate** (Ctrl+C, Ctrl+X, Ctrl+V, Ctrl+D) work with files and folders in Library, with objects, folders and components in Objects, and with items in the scene. A copy brings what it needs: images, sounds, animations, scripts and brush. What the project already has is reused. Copied Library files can also be pasted in Windows, and files copied in Windows can be pasted in Library. To take something to another project, copy in one editor and paste in the other, or use **Send to open editor** in the right-click menu. Cutting between projects copies.

## Folder projects

New folder projects keep original .aseprite, .ase, PNG, WAV and C# files under Assets with the paths shown in Library. The generated Object card is a .prefab. Use that card to create animated, independently scripted brushes. Use the Library overflow menu to import a whole directory, or drag it from Windows. The optional project tree is available from the same menu.

In tile painting mode choose Pen, Rectangle, Circle, Bucket or Area brush in Library. Area brush paints a disk of tiles continuously along the drag. Set its radius in cells or scroll over the scene. Ctrl+scroll still zooms. Right-drag erases with the same radius, and undo restores the whole stroke. Drag from the center to set a circle radius. Shift temporarily selects a rectangle. Right-click erases. Ctrl samples the active plane. Bucket fills four-connected matching cells, including rotation and collision state. On infinite maps, empty space cannot be flooded. Fill a rectangle first. The safety limit is 65,536 cells per rectangle, circle bounding box or connected fill. Locked and hidden layers reject painting. Undo reverts a stroke.



Use File → Save as folder and choose an empty directory. A small .ely manifest opens the folder. Legacy single-file projects remain readable. See [Folder projects](#project-folders-and-copying) for conversion, API and conflict handling.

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

Ctrl-click toggles the frontmost sprite or one hierarchy row. Shift-click extends a range in the hierarchy or asset list. In the scene it selects one target. Canvas editing keeps one active widget. Release modifiers before dragging. Drag a selected body to move the group. Ctrl+A selects editable objects when the scene has focus. Edit offers six edge and center alignments and two equal center distributions. Selection roots move together with descendants. Ctrl+C copies subtrees, Ctrl+V pastes into another scene of this project with a 16-unit offset. IDs, internal parent links, exact ID-valued component settings, sprite and sound references are remapped. Text names, external IDs and arbitrary source code are unchanged. The clipboard is local to the open project.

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

## Scripting and editor panels

Run sdk/InstallCompiler.ps1 once for the optional pinned Microsoft Roslyn 4.12 toolset. Projects still target the Windows .NET Framework runtime. Without it the legacy compiler remains available. During a saved folder play session edit a linked .cs externally and press Ctrl+Shift+R. Review changes before confirming execution. Compilation and field binding precede replacement. The same entity and compatible public scalar fields survive. Stop releases old subscriptions. OnReload on the new instance replaces Start. Private state and delegates are not migrated. Trusted constructors and callbacks may have side effects that cannot be rolled back. Stop and restart after structural changes.

Window → Open plugin panel loads one trusted DLL implementing Asteria.IEditorPanel against Asteria.Runtime.dll. Create receives a detached Project snapshot and returns a WinForms Control. The panel has full user permissions. There is no automatic plugin discovery.

## Explorer and hierarchy

Select a folder to narrow thumbnails. Click the path to go up. Multi-word search matches names and paths across folders. Escape clears the search. Hover a thumbnail to check its path. Right-click a hierarchy item or press F2 to rename and replace its base sprite without losing ID or components. Active animation frames still override the base image.

Scene → Create or edit canvas activates the scene’s named Canvas. Double-click it or a nested widget to edit. A script can bind data in Update with Canvas.Find("Health").Value = health / 100f. Subscribe to Canvas.Click in Start and unsubscribe in Stop.

## Library selection and folders

**Library → All** shows folders, images, audio, scripts, objects and brush cards in one grid. Choose **Brushes** to narrow the same grid to brushes and their paths. Both filters share the current directory and search. Click a folder to open it. Use the path segments, back chevron, or up arrow to navigate. Search spans folders. The slider changes thumbnail size. + Folder creates a directory, Import adds assets, and the overflow menu includes C# creation. Use **+ Brush** to create a brush. Existing asset and brush paths appear together, with one card for each matching path. Use **••• → Folder actions** inside a folder to organize its contents. Renaming or moving a shared folder affects both kinds of resources. Move individual brushes via their context menu. Select ordinary assets for batch drag and drop. Ctrl+A selects ordinary assets, excluding paint tools.

Click a brush in either filter to paint directly. Contextual controls offer Edit and Stop, with radius and quantity for area brushes. Press Esc to stop. Saved docking layouts keep Library and discard the obsolete Brushes tab. An empty split collapses automatically.

Ctrl-click toggles one file. Shift-click selects an interval in the grid. Ctrl+A selects the current folder or search results when a file has focus. Drag selected files without modifiers onto a folder or a path segment. Hold near the upper or lower edge to scroll. Use Ctrl+Shift+M for a destination picker. Duplicate names cancel the whole batch. Undo and redo operate on the complete move. Use the brush context menu to move a brush.

## Orchard Lab · tree placement and depth

Open Orchard Lab.ely and select Five trees in Library → Brushes. Right-click → Edit, choose a variant and click Placement. Use the three tools beneath the preview. Drag the gold pivot to set a custom planting point, drag a green rectangle to size the solid hitbox or drag from the pivot to set the blue occupancy radius. Apply commits one edit. The preview crop and the game share the source sheet. Ignore transparent margins scans nonzero alpha inside the individual cell. Transparent padding remains part of the sprite's size. Presets include Center, Bottom center and Top center. Existing variants default to Legacy, which places by center and sorts by the bottom edge. Preset and custom pivots affect future placement and depth. The sprite transform still rotates around its center.

Scene → Layers and parallax enables Y sorting per scene layer. Placement also exposes this layer setting. Higher layers draw last. Within an enabled layer, greater world Y at the pivot draws last. Unanchored sprites use the bottom edge. Ties retain insertion order. Tile planes keep their existing order. The example places the lantern and trees on layer 3. Move with WASD and observe the optional OcclusionFade script.

Free and area modes compare placed pivot points on the same layer. Prevent overlap requires at least the sum of the two occupancy radii. Minimum distance adds a lower bound even with overlap prevention off. The larger requirement wins. Painted objects and sprites with an explicit positive occupancy radius participate. Ordinary backgrounds and tile cells do not. Collision and canopy size do not affect spacing. Red crosses are skipped. Each area candidate has up to 32 random attempts, so a crowded area can yield fewer trees. The area eraser only affects this brush on the active layer.

The wheel over the scene changes area radius by four world units per notch, or more when zoomed out. Ctrl+wheel zooms. Outside area mode, wheel zooms normally. Area density multiplies Count and rounds to the nearest whole number, with halves rounded up. In free mode 50% doubles stroke spacing. Zero density prevents placement. Weights are relative when Randomize is on. Orchard Lab uses 4/3/2/1/0 for 40/30/20/10/0 percent. All-zero random weights skip painting. Turn Randomize off to select a specific variant manually, including one with zero weight.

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

In Library, click + Brush to create a brush or use + beside the variants to append cells. Select one image, enter Columns and Rows and inspect the grid before applying. For five trees in one row use 5 × 1. For a vertical strip use 1 × 5. The default 1 × 1 keeps the full sprite. Sheets support up to 256 cells, including transparent cells, with no padding or gutters. Prefabs use their own art.

Open Brush Lab Sheets.ely and choose Five trees. Area mode shows three crosses. Click to place, right-click to erase, or switch to Free for single trees. Double-click the card and choose each variant to paint its trunk box. Weights, dimensions, scripts and colliders are independent for free and area placements. Grid mode uses tile collision. Changing a variant affects future stamps only.

In C#, call `brush.AddSheet(image, 5, 1)` on a SceneBrush with an image asset from the project. This appends variants in row order. Each placed sprite references a single-frame Sheet clip sharing the source image. Replacing the clip or playing another animation changes the visible frame. Keep the original sheet layout when updating the PNG.

## Brush dock

Click a brush card in Library to select and start painting. The small icon identifies free, grid or area mode. The opposite corner shows a symbol or variant count. Right-click a brush card to edit, rename, duplicate or delete it. Delete applies only to the focused brush card. Duplicating creates separate settings and variants using the original assets. Deleting stops painting and keeps placed objects, map cells and resources. Ctrl+Z and Ctrl+Y undo and redo these edits. Right-click an image in the Library grid to create a brush, append variants, insert a sprite or replace one selected sprite. Brush destinations include their gallery position, mode and layer to distinguish repeated names. Replacement preserves geometry, colliders and scripts and clears the default animation selection without deleting clips. Double-click to inspect a variant. Click the large + to choose an image or prefab, name, badge, mode and layer. The smaller + beside the variant selector adds another image. Use the Brush and Variant buttons to switch settings.

Area shows three X marks by default. Their locations and variants are retained until the stamp is placed. Radius is 8–512 world pixels. Count is 1–32 per stamp. Set Spacing to the distance in world pixels between applications during a drag. Scatter only applies to Free. Area tries up to 32 candidate centers per mark to reduce overlaps on the same layer. Dense scenes, large art and map edges can force overlaps. The preview uses object centers and axis-aligned dimensions. Right-drag erases centers within the circle for the same brush and layer only. Locked and hidden layers reject painting. Esc stops. Ctrl+Z undoes a whole stroke, Ctrl+Y restores it.

Set Randomize and per-variant Weight for weighted selection. Set Randomize off to use the selected variant. Grid mode uses a matching layer and cell size with the existing tile controls. Free mode keeps single placements. Old .ely brushes open as Free or Grid. The SDK stores SceneBrush.Mode, Radius, Amount, Symbol and Variants on Project.SceneBrushes. These are editor settings. Games render the painted objects and cells.

For each free variant drag a rectangle over its preview. A green box sets Solid and OverrideCollider. Uncheck Solid to disable the override box. Leave OverrideCollider off to preserve the original prefab shape. Changes affect future placements. Import OcclusionFade.cs and select it below the preview or attach it to a prefab. Set TargetName or TargetTag in Fields, or use the default Player. The upper visual region fades to FadedOpacity and restores on exit. UpperPercent and FadeSeconds are independent of the solid box. This example assumes axis-aligned art. Scripts receive ordinary Item.Opacity (0–100).

## Dense scenes

Project.LoadForPlay(path, 64) reads a folder manifest or legacy snapshot. It retains encoded resources, decoding images when first requested. The default budget is 64 MiB of decoded pixels plus an independent 64 MiB GPU texture budget. An oversized image may exceed the limit until the next request. Do not keep references to streamed bitmaps. The editor and Project.Load still eagerly validate images. Use the regular loader for editing and rebuild SDK code after the Asset.Image field-to-property change.

Game2D.SpatialCulling defaults to true. A 256-pixel grid filters draw candidates in scenes with at least 384 objects. Large sprites and parallax layers stay eligible. RenderCandidates reports the broad-phase count. Culling does not suspend simulation. Movement checks still scan objects and heavy scripts or collisions can dominate frame time. The supported path is single-threaded drawing.

The optional Lantern Grove example uses weighted vegetation brushes. WASD or arrows move the lantern. Click Speed to toggle movement speed. Walk behind the trees and compare their faded upper region to the solid trunk. In the editor choose Library → Brushes → Edit, then drag on a variant preview. To generate the built-in example from a source build run the editor with --grove in a short, writable directory. It creates a unique output folder.

## Rendering

Game → Graphics and materials enables OpenGL in Play and Windows builds. It is opt-in. Use a #RRGGBB sprite tint. Radius enables one radial light at LightX/LightY or Follow (object name). Ambient controls base brightness. Shadows are offset silhouettes. Particles emits up to 2048 glowing squares. Shader is the body of GLSL 1.20 vec4 material(vec4 color, vec2 uv) with premultiplied color. Default is return color; . Review shader code before use. Exposure and Vignette apply in a second pass. UI stays sharp above it.

Set Scene.Graphics.OpenGL before starting or game.GraphicsOptions.OpenGL during play. Read Game2D.Backend and DrawCalls after drawing. Adjacent sprites and tiles sharing a texture batch together. The Windows compatibility context uses framebuffer readback for WinForms composition. The editor viewport and fallback use GDI+ without GPU effects.




## Brush folders

Set `brush.Folder = "Meadow/Trees";` on a SceneBrush. The default empty string means the gallery root. Paths use / and appear alongside matching asset locations in Library. Parent folders are inferred. Project.BrushFolders also stores explicit folders, including empty ones. Use the folder grid or Up to navigate. + Folder creates a subfolder and + Brush uses the current folder. Use the dots to rename or move the current folder or remove an empty folder. Right-click a card and select Move to folder to relocate it. Undo and redo preserve brush IDs and painted objects.

## Infinite World

F8 displays candidate and drawn sprite counts, timing, followed position and a current solid contact if present. A hidden layer can still be solid. Check the layer and tile or sprite reported before removing a collider. Infinite cameras can cross zero, the reference size and 8,192. A dashed editor guide appears only near the technical coordinate limit at ±8,388,608 on each axis. Keep content inside it. The camera center stops at that limit. The engine does not add a physical wall there.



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
## Docking the workspace

Drag a tab over the left, right, upper or lower part of another panel. Release when the outline previews the desired half. The center or title bar groups tabs. Drag a divider to resize. Hierarchy, Scene, Inspector, Canvas, Library and Console each have a tab. Canvas properties are separate, while visual editing stays in Scene.

Right-click a tool tab and choose Float panel. Close the floating tool window to dock it again. Scene stays inside the main window. Window > Reset workspace restores the default. Docking changes and divider positions are stored in %LOCALAPPDATA%/Asteria/panels-v1.txt. Floating windows last for the current session. Very small splits may need scrolling. The workspace file is separate from .ely data.

## Bulk edits

A paste or brush stroke is one undo step. The hierarchy appends new rows when the existing order is unchanged. Sorting, changing parents, deleting and filtering can still require a full rebuild. Large snapshots still incur a synchronous serialization cost before background recovery writes.
## Contents of reusable objects

Right-click a scene instance and choose **Save as object**. Open the new block card in Library and click **Contents**. Add an image with the picker or drag an asset from the folder tree on the right. Set the grid size and the selected cell, define a default image and select an animation if needed. You can drag images or C# scripts from Library straight onto the block card.

Use **Collider**, **Rigid body**, **Animation**, **+ Attach** and **Fields** to configure the model. Saving with **Update linked instances in all scenes** updates placements made by a brush. Each placement keeps its transform and local overrides. Use **Reset instance properties** to apply defaults over overrides while keeping placement and explicit sprite choice.

Right-click the block card to generate an object brush or tile brush from its images. Each image entry becomes a weighted variant. A tile brush uses a static atlas cell. An object brush can place animated instances.

Click a Library folder once to select it and twice to open it. **Delete folder** removes an empty folder or offers to move its contents one level up. The image selectors include an ellipsis button to browse folders and thumbnails.
